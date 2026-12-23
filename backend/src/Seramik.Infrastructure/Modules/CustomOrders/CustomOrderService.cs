using System.Net;
using Microsoft.EntityFrameworkCore;
using Seramik.Application.Common.Interfaces;
using Seramik.Application.Modules.CustomOrders;
using Seramik.Domain.Modules.Audit;
using Seramik.Domain.Modules.CustomOrders;
using Seramik.Domain.Modules.Notifications;
using Seramik.Domain.Modules.Orders;
using Seramik.Infrastructure.Persistence;

namespace Seramik.Infrastructure.Modules.CustomOrders;

public sealed class CustomOrderStateMachine : ICustomOrderStateMachine
{
    private static readonly IReadOnlyDictionary<CustomOrderStatus, CustomOrderStatus[]> AllowedTransitions =
        new Dictionary<CustomOrderStatus, CustomOrderStatus[]>
        {
            [CustomOrderStatus.PendingReview] = [CustomOrderStatus.UnderReview, CustomOrderStatus.QuoteSent, CustomOrderStatus.Cancelled],
            [CustomOrderStatus.UnderReview] = [CustomOrderStatus.QuoteSent, CustomOrderStatus.Cancelled],
            [CustomOrderStatus.QuoteSent] = [CustomOrderStatus.QuoteApproved, CustomOrderStatus.QuoteRejected, CustomOrderStatus.UnderReview, CustomOrderStatus.QuoteSent, CustomOrderStatus.Cancelled],
            [CustomOrderStatus.QuoteRejected] = [CustomOrderStatus.UnderReview, CustomOrderStatus.QuoteSent, CustomOrderStatus.Cancelled],
            [CustomOrderStatus.QuoteApproved] = [CustomOrderStatus.Paid, CustomOrderStatus.Cancelled],
            [CustomOrderStatus.Paid] = [CustomOrderStatus.InProduction, CustomOrderStatus.Cancelled],
            [CustomOrderStatus.InProduction] = [CustomOrderStatus.ReadyToShip, CustomOrderStatus.Cancelled],
            [CustomOrderStatus.ReadyToShip] = [CustomOrderStatus.Shipped, CustomOrderStatus.Completed],
            [CustomOrderStatus.Shipped] = [CustomOrderStatus.Completed],
            [CustomOrderStatus.Completed] = [],
            [CustomOrderStatus.Cancelled] = []
        };

    public bool CanTransition(CustomOrderStatus from, CustomOrderStatus to)
    {
        return AllowedTransitions.TryGetValue(from, out var allowed) && allowed.Contains(to);
    }

    public void EnsureValidTransition(CustomOrderStatus from, CustomOrderStatus to)
    {
        if (!CanTransition(from, to))
        {
            throw new InvalidOperationException($"Geçersiz özel sipariş durum geçişi: {from} → {to}.");
        }
    }
}

public sealed class CustomOrderService : ICustomOrderService
{
    private const int MaxAttachmentCount = 5;

    private readonly AppDbContext _db;
    private readonly IPrivateFileStorage _privateStorage;
    private readonly ICustomOrderStateMachine _stateMachine;

    public CustomOrderService(
        AppDbContext db,
        IPrivateFileStorage privateStorage,
        ICustomOrderStateMachine stateMachine)
    {
        _db = db;
        _privateStorage = privateStorage;
        _stateMachine = stateMachine;
    }

    public async Task<CustomOrderDetailDto> CreateRequestAsync(
        Guid userId,
        CreateCustomOrderRequestDto request,
        IReadOnlyList<CustomOrderFileInput> files,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.Description) || request.Description.Trim().Length < 10)
        {
            throw new InvalidOperationException("Özel sipariş açıklaması en az 10 karakter olmalıdır.");
        }

        if (request.Description.Length > 4000)
        {
            throw new InvalidOperationException("Özel sipariş açıklaması en fazla 4000 karakter olabilir.");
        }

        if (request.BudgetMin is < 0 || request.BudgetMax is < 0)
        {
            throw new InvalidOperationException("Bütçe değerleri negatif olamaz.");
        }

        if (request.BudgetMin.HasValue && request.BudgetMax.HasValue && request.BudgetMax < request.BudgetMin)
        {
            throw new InvalidOperationException("Maksimum bütçe minimum bütçeden küçük olamaz.");
        }

        if (files.Count > MaxAttachmentCount)
        {
            throw new InvalidOperationException($"En fazla {MaxAttachmentCount} referans görsel yüklenebilir.");
        }

        var user = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId && !u.IsDeleted, ct)
            ?? throw new KeyNotFoundException("Kullanıcı bulunamadı.");

        var requestNumber = await GenerateNextNumberAsync("custom_order_number_seq", "CST", ct);
        var entity = new CustomOrderRequest
        {
            RequestNumber = requestNumber,
            UserId = userId,
            Description = request.Description.Trim(),
            DesiredDate = request.DesiredDate,
            BudgetMin = request.BudgetMin,
            BudgetMax = request.BudgetMax,
            Currency = "TRY",
            Status = CustomOrderStatus.PendingReview
        };

        var uploadedKeys = new List<string>();
        try
        {
            foreach (var file in files)
            {
                if (file.Length <= 0)
                {
                    throw new InvalidOperationException("Boş dosya yüklenemez.");
                }

                var uploaded = await _privateStorage.UploadImageAsync(
                    file.Stream,
                    file.FileName,
                    $"custom-orders/{entity.Id:N}",
                    ct);
                uploadedKeys.Add(uploaded.StorageKey);

                _db.CustomOrderAttachments.Add(new CustomOrderAttachment
                {
                    CustomOrderRequestId = entity.Id,
                    StorageKey = uploaded.StorageKey,
                    OriginalFileName = Path.GetFileName(file.FileName),
                    ContentType = uploaded.ContentType,
                    FileSizeBytes = uploaded.FileSizeBytes
                });
            }

            _db.CustomOrderRequests.Add(entity);
            _db.CustomOrderStatusHistories.Add(new CustomOrderStatusHistory
            {
                CustomOrderRequestId = entity.Id,
                FromStatus = CustomOrderStatus.PendingReview,
                ToStatus = CustomOrderStatus.PendingReview,
                Note = "Özel sipariş talebi oluşturuldu.",
                ActorId = userId
            });

            var locale = NormalizeLocale(request.Locale);
            EnqueueCustomerStatusEmail(user.Email, user.FirstName, entity.RequestNumber, "Talep Alındı", "Request Received",
                locale == "en"
                    ? $"Your custom order request {entity.RequestNumber} has been received. We will review your references and prepare a quote."
                    : $"{entity.RequestNumber} numaralı özel sipariş talebiniz alındı. Referanslarınızı inceleyip size en kısa sürede teklif sunacağız.",
                locale);

            await EnqueueAdminNotificationAsync(entity.RequestNumber, user.Email ?? userId.ToString(), entity.Description, ct);
            await _db.SaveChangesAsync(ct);
        }
        catch
        {
            foreach (var key in uploadedKeys)
            {
                await _privateStorage.DeleteAsync(key, CancellationToken.None);
            }
            throw;
        }

        return await GetDetailAsync(entity.Id, userId, isAdminOrStaff: false, ct);
    }

    public async Task<IReadOnlyList<CustomOrderSummaryDto>> GetMyRequestsAsync(Guid userId, CancellationToken ct = default)
    {
        var list = await _db.CustomOrderRequests
            .AsNoTracking()
            .Where(r => r.UserId == userId)
            .OrderByDescending(r => r.CreatedAt)
            .Select(r => new
            {
                r.Id,
                r.RequestNumber,
                r.Status,
                r.Description,
                r.DesiredDate,
                r.BudgetMin,
                r.BudgetMax,
                r.Currency,
                r.LinkedOrderId,
                AttachmentCount = r.Attachments.Count,
                QuoteCount = r.Quotes.Count,
                r.CreatedAt
            })
            .ToListAsync(ct);

        var orderIds = list.Where(x => x.LinkedOrderId.HasValue).Select(x => x.LinkedOrderId!.Value).Distinct().ToList();
        var orderMap = orderIds.Count > 0
            ? await _db.Orders.AsNoTracking()
                .Where(o => orderIds.Contains(o.Id))
                .ToDictionaryAsync(o => o.Id, o => o.OrderNumber, ct)
            : new Dictionary<Guid, string>();

        return list.Select(r => new CustomOrderSummaryDto(
            r.Id,
            r.RequestNumber,
            r.Status,
            r.Description.Length > 140 ? r.Description[..140] + "…" : r.Description,
            r.DesiredDate,
            r.BudgetMin,
            r.BudgetMax,
            r.Currency,
            r.LinkedOrderId,
            r.LinkedOrderId.HasValue && orderMap.TryGetValue(r.LinkedOrderId.Value, out var ordNo) ? ordNo : null,
            r.AttachmentCount,
            r.QuoteCount,
            r.CreatedAt)).ToList();
    }

    public async Task<CustomOrderDetailDto> GetDetailAsync(
        Guid requestId,
        Guid? actorUserId,
        bool isAdminOrStaff,
        CancellationToken ct = default)
    {
        var req = await _db.CustomOrderRequests
            .AsNoTracking()
            .Include(r => r.Attachments)
            .Include(r => r.Quotes)
            .Include(r => r.StatusHistory)
            .FirstOrDefaultAsync(r => r.Id == requestId, ct)
            ?? throw new KeyNotFoundException("Özel sipariş talebi bulunamadı.");

        if (!isAdminOrStaff && (!actorUserId.HasValue || req.UserId != actorUserId.Value))
        {
            throw new KeyNotFoundException("Özel sipariş talebi bulunamadı.");
        }

        string? customerEmail = req.GuestEmail;
        string? customerName = req.GuestName;
        if (req.UserId.HasValue)
        {
            var user = await _db.Users.AsNoTracking()
                .Where(u => u.Id == req.UserId.Value)
                .Select(u => new { u.Email, u.FirstName, u.LastName })
                .FirstOrDefaultAsync(ct);
            if (user is not null)
            {
                customerEmail = user.Email;
                customerName = $"{user.FirstName} {user.LastName}".Trim();
            }
        }

        string? linkedOrderNumber = null;
        if (req.LinkedOrderId.HasValue)
        {
            linkedOrderNumber = await _db.Orders.AsNoTracking()
                .Where(o => o.Id == req.LinkedOrderId.Value)
                .Select(o => o.OrderNumber)
                .FirstOrDefaultAsync(ct);
        }

        return new CustomOrderDetailDto(
            req.Id,
            req.RequestNumber,
            req.UserId,
            customerEmail,
            customerName,
            req.Description,
            req.DesiredDate,
            req.BudgetMin,
            req.BudgetMax,
            req.Currency,
            isAdminOrStaff ? req.AdminNote : null,
            req.Status,
            req.LinkedOrderId,
            linkedOrderNumber,
            req.Attachments
                .OrderBy(a => a.CreatedAt)
                .Select(a => new CustomOrderAttachmentDto(a.Id, a.OriginalFileName, a.ContentType, a.FileSizeBytes, a.CreatedAt))
                .ToList(),
            req.Quotes
                .OrderByDescending(q => q.CreatedAt)
                .Select(q => new CustomOrderQuoteDto(q.Id, q.QuoteNumber, q.Amount, q.Currency, q.EstimatedProductionDays, q.ValidUntil, q.Note, q.Status, q.CreatedAt))
                .ToList(),
            req.StatusHistory
                .OrderBy(h => h.CreatedAt)
                .Select(h => new CustomOrderStatusHistoryDto(h.Id, h.FromStatus, h.ToStatus, h.Note, h.ActorId, h.CreatedAt))
                .ToList(),
            req.CreatedAt,
            req.UpdatedAt);
    }

    public async Task<(byte[] Content, string ContentType, string FileName)> GetAttachmentAsync(
        Guid requestId,
        Guid attachmentId,
        Guid? actorUserId,
        bool isAdminOrStaff,
        CancellationToken ct = default)
    {
        var att = await _db.CustomOrderAttachments
            .AsNoTracking()
            .Include(a => a.CustomOrderRequest)
            .FirstOrDefaultAsync(a => a.Id == attachmentId && a.CustomOrderRequestId == requestId, ct)
            ?? throw new KeyNotFoundException("Ek dosya bulunamadı.");

        if (!isAdminOrStaff && (!actorUserId.HasValue || att.CustomOrderRequest.UserId != actorUserId.Value))
        {
            throw new KeyNotFoundException("Ek dosya bulunamadı.");
        }

        var bytes = await _privateStorage.ReadBytesAsync(att.StorageKey, ct);
        return (bytes, att.ContentType, att.OriginalFileName);
    }

    public async Task<AcceptCustomOrderQuoteResponse> AcceptQuoteAsync(
        Guid requestId,
        Guid quoteId,
        Guid userId,
        AcceptCustomOrderQuoteRequest? dto,
        CancellationToken ct = default)
    {
        var req = await _db.CustomOrderRequests
            .Include(r => r.Quotes)
            .FirstOrDefaultAsync(r => r.Id == requestId, ct)
            ?? throw new KeyNotFoundException("Özel sipariş talebi bulunamadı.");

        if (req.UserId != userId)
        {
            throw new KeyNotFoundException("Özel sipariş talebi bulunamadı.");
        }

        var quote = req.Quotes.FirstOrDefault(q => q.Id == quoteId)
            ?? throw new KeyNotFoundException("Teklif bulunamadı.");

        if (quote.Status != QuoteStatus.Sent)
        {
            throw new InvalidOperationException("Yalnızca geçerli durumdaki bir teklif kabul edilebilir.");
        }

        var now = DateTimeOffset.UtcNow;
        if (quote.ValidUntil <= now)
        {
            quote.Status = QuoteStatus.Expired;
            await _db.SaveChangesAsync(ct);
            throw new InvalidOperationException("Teklifin geçerlilik süresi dolmuştur.");
        }

        _stateMachine.EnsureValidTransition(req.Status, CustomOrderStatus.QuoteApproved);

        var user = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, ct)
            ?? throw new KeyNotFoundException("Kullanıcı bulunamadı.");

        Address? savedAddress = null;
        if (dto?.ShippingAddressId is Guid addrId)
        {
            savedAddress = await _db.Addresses.AsNoTracking()
                .FirstOrDefaultAsync(a => a.Id == addrId && a.UserId == userId, ct)
                ?? throw new KeyNotFoundException("Seçilen adres bulunamadı.");
        }
        else
        {
            savedAddress = await _db.Addresses.AsNoTracking()
                .Where(a => a.UserId == userId)
                .OrderByDescending(a => a.IsDefault)
                .ThenByDescending(a => a.CreatedAt)
                .FirstOrDefaultAsync(ct);
        }

        var legalVersion = await _db.SiteSettings.AsNoTracking()
            .Where(s => s.Key == "LegalDocumentVersion")
            .Select(s => s.Value)
            .FirstOrDefaultAsync(ct) ?? "2026.1";

        var orderNumber = await GenerateNextNumberAsync("order_number_seq", "SRM", ct);
        var firstName = savedAddress?.FirstName ?? (string.IsNullOrWhiteSpace(user.FirstName) ? "Müşteri" : user.FirstName);
        var lastName = savedAddress?.LastName ?? (string.IsNullOrWhiteSpace(user.LastName) ? "Seramik" : user.LastName);
        var phone = savedAddress?.Phone ?? (string.IsNullOrWhiteSpace(user.PhoneNumber) ? "+905000000000" : user.PhoneNumber);
        var line1 = savedAddress?.AddressLine1 ?? "Atölye ile adres netleştirilecek";
        var city = savedAddress?.City ?? "İstanbul";
        var district = savedAddress?.District ?? "Kadıköy";
        var country = savedAddress?.Country ?? "Türkiye";

        await using var tx = await _db.Database.BeginTransactionAsync(ct);

        var prevStatus = req.Status;
        quote.Status = QuoteStatus.Accepted;
        req.Status = CustomOrderStatus.QuoteApproved;

        var order = new Order
        {
            UserId = userId,
            CustomOrderRequestId = req.Id,
            OrderNumber = orderNumber,
            Status = OrderStatus.PendingPayment,
            ContactEmail = user.Email ?? string.Empty,
            ContactPhone = phone,
            Subtotal = quote.Amount,
            ShippingCost = 0m,
            DiscountAmount = 0m,
            GiftCardAmount = 0m,
            TotalAmount = quote.Amount,
            Currency = quote.Currency,
            LegalConsentAcceptedAt = now,
            LegalDocumentVersion = legalVersion,
            ShippingFirstName = firstName,
            ShippingLastName = lastName,
            ShippingPhone = phone,
            ShippingAddressLine1 = line1,
            ShippingAddressLine2 = savedAddress?.AddressLine2,
            ShippingCity = city,
            ShippingDistrict = district,
            ShippingPostalCode = savedAddress?.PostalCode,
            ShippingCountry = country,
            BillingFirstName = firstName,
            BillingLastName = lastName,
            BillingPhone = phone,
            BillingAddressLine1 = line1,
            BillingAddressLine2 = savedAddress?.AddressLine2,
            BillingCity = city,
            BillingDistrict = district,
            BillingPostalCode = savedAddress?.PostalCode,
            BillingCountry = country
        };

        _db.Orders.Add(order);
        _db.OrderItems.Add(new OrderItem
        {
            OrderId = order.Id,
            ItemKind = OrderItemKind.Product,
            ProductNameSnapshot = $"Kişiye Özel Sipariş ({req.RequestNumber})",
            VariantNameSnapshot = $"Teklif: {quote.QuoteNumber} · ~{quote.EstimatedProductionDays} gün",
            UnitPriceSnapshot = quote.Amount,
            Currency = quote.Currency,
            Quantity = 1,
            TotalPrice = quote.Amount
        });
        _db.OrderStatusHistories.Add(new OrderStatusHistory
        {
            OrderId = order.Id,
            FromStatus = OrderStatus.PendingPayment,
            ToStatus = OrderStatus.PendingPayment,
            Note = $"Özel sipariş teklifi ({quote.QuoteNumber}) kabul edildi.",
            ActorId = userId
        });

        req.LinkedOrderId = order.Id;
        _db.CustomOrderStatusHistories.Add(new CustomOrderStatusHistory
        {
            CustomOrderRequestId = req.Id,
            FromStatus = prevStatus,
            ToStatus = CustomOrderStatus.QuoteApproved,
            Note = $"Teklif ({quote.QuoteNumber}) onaylandı. Sipariş: {orderNumber}",
            ActorId = userId
        });

        var locale = NormalizeLocale(dto?.Locale);
        EnqueueCustomerStatusEmail(user.Email, firstName, req.RequestNumber, "Teklif Onaylandı", "Quote Approved",
            locale == "en"
                ? $"You approved quote {quote.QuoteNumber} ({quote.Amount:0.00} {quote.Currency}). Order {orderNumber} is ready for payment."
                : $"{quote.QuoteNumber} numaralı teklifi ({quote.Amount:0.00} {quote.Currency}) onayladınız. {orderNumber} numaralı siparişiniz ödeme için hazır.",
            locale);

        await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return new AcceptCustomOrderQuoteResponse(req.Id, req.RequestNumber, order.Id, order.OrderNumber);
    }

    public async Task<CustomOrderDetailDto> RejectQuoteAsync(
        Guid requestId,
        Guid quoteId,
        Guid userId,
        string? reason,
        CancellationToken ct = default)
    {
        var req = await _db.CustomOrderRequests
            .Include(r => r.Quotes)
            .FirstOrDefaultAsync(r => r.Id == requestId, ct)
            ?? throw new KeyNotFoundException("Özel sipariş talebi bulunamadı.");

        if (req.UserId != userId)
        {
            throw new KeyNotFoundException("Özel sipariş talebi bulunamadı.");
        }

        var quote = req.Quotes.FirstOrDefault(q => q.Id == quoteId)
            ?? throw new KeyNotFoundException("Teklif bulunamadı.");

        if (quote.Status != QuoteStatus.Sent)
        {
            throw new InvalidOperationException("Yalnızca gönderilmiş teklifler reddedilebilir.");
        }

        _stateMachine.EnsureValidTransition(req.Status, CustomOrderStatus.QuoteRejected);

        var prevStatus = req.Status;
        quote.Status = QuoteStatus.Rejected;
        req.Status = CustomOrderStatus.QuoteRejected;

        _db.CustomOrderStatusHistories.Add(new CustomOrderStatusHistory
        {
            CustomOrderRequestId = req.Id,
            FromStatus = prevStatus,
            ToStatus = CustomOrderStatus.QuoteRejected,
            Note = string.IsNullOrWhiteSpace(reason) ? "Müşteri teklifi reddetti." : reason.Trim(),
            ActorId = userId
        });

        var user = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, ct);
        EnqueueCustomerStatusEmail(user?.Email, user?.FirstName, req.RequestNumber, "Teklif Reddedildi", "Quote Rejected",
            $"Teklif ({quote.QuoteNumber}) reddedildi.", "tr");

        await _db.SaveChangesAsync(ct);
        return await GetDetailAsync(req.Id, userId, isAdminOrStaff: false, ct);
    }

    public async Task<CustomOrderDetailDto> CancelMyRequestAsync(
        Guid requestId,
        Guid userId,
        string? reason,
        CancellationToken ct = default)
    {
        var req = await _db.CustomOrderRequests
            .Include(r => r.Quotes)
            .FirstOrDefaultAsync(r => r.Id == requestId, ct)
            ?? throw new KeyNotFoundException("Özel sipariş talebi bulunamadı.");

        if (req.UserId != userId)
        {
            throw new KeyNotFoundException("Özel sipariş talebi bulunamadı.");
        }

        _stateMachine.EnsureValidTransition(req.Status, CustomOrderStatus.Cancelled);

        var prevStatus = req.Status;
        req.Status = CustomOrderStatus.Cancelled;
        foreach (var q in req.Quotes.Where(q => q.Status is QuoteStatus.Draft or QuoteStatus.Sent))
        {
            q.Status = QuoteStatus.Expired;
        }

        _db.CustomOrderStatusHistories.Add(new CustomOrderStatusHistory
        {
            CustomOrderRequestId = req.Id,
            FromStatus = prevStatus,
            ToStatus = CustomOrderStatus.Cancelled,
            Note = string.IsNullOrWhiteSpace(reason) ? "Talep müşteri tarafından iptal edildi." : reason.Trim(),
            ActorId = userId
        });

        var user = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, ct);
        EnqueueCustomerStatusEmail(user?.Email, user?.FirstName, req.RequestNumber, "Talep İptal Edildi", "Request Cancelled",
            $"{req.RequestNumber} numaralı özel sipariş talebiniz iptal edildi.", "tr");

        await _db.SaveChangesAsync(ct);
        return await GetDetailAsync(req.Id, userId, isAdminOrStaff: false, ct);
    }

    public async Task<PagedCustomOrderListDto> ListAllAsync(
        CustomOrderStatus? status,
        int page,
        int pageSize,
        CancellationToken ct = default)
    {
        var safePage = Math.Max(1, page);
        var safeSize = Math.Clamp(pageSize, 1, 50);

        var query = _db.CustomOrderRequests.AsNoTracking().AsQueryable();
        if (status.HasValue)
        {
            query = query.Where(r => r.Status == status.Value);
        }

        var total = await query.CountAsync(ct);
        var rows = await query
            .OrderByDescending(r => r.CreatedAt)
            .Skip((safePage - 1) * safeSize)
            .Take(safeSize)
            .Select(r => new
            {
                r.Id,
                r.RequestNumber,
                r.Status,
                r.Description,
                r.DesiredDate,
                r.BudgetMin,
                r.BudgetMax,
                r.Currency,
                r.LinkedOrderId,
                AttachmentCount = r.Attachments.Count,
                QuoteCount = r.Quotes.Count,
                r.CreatedAt
            })
            .ToListAsync(ct);

        var orderIds = rows.Where(x => x.LinkedOrderId.HasValue).Select(x => x.LinkedOrderId!.Value).Distinct().ToList();
        var orderMap = orderIds.Count > 0
            ? await _db.Orders.AsNoTracking()
                .Where(o => orderIds.Contains(o.Id))
                .ToDictionaryAsync(o => o.Id, o => o.OrderNumber, ct)
            : new Dictionary<Guid, string>();

        var items = rows.Select(r => new CustomOrderSummaryDto(
            r.Id,
            r.RequestNumber,
            r.Status,
            r.Description.Length > 140 ? r.Description[..140] + "…" : r.Description,
            r.DesiredDate,
            r.BudgetMin,
            r.BudgetMax,
            r.Currency,
            r.LinkedOrderId,
            r.LinkedOrderId.HasValue && orderMap.TryGetValue(r.LinkedOrderId.Value, out var ordNo) ? ordNo : null,
            r.AttachmentCount,
            r.QuoteCount,
            r.CreatedAt)).ToList();

        return new PagedCustomOrderListDto(items, total, safePage, safeSize);
    }

    public async Task<CustomOrderDetailDto> ChangeStatusAsync(
        Guid requestId,
        UpdateCustomOrderStatusRequest dto,
        Guid actorId,
        CancellationToken ct = default)
    {
        var req = await _db.CustomOrderRequests
            .Include(r => r.Quotes)
            .FirstOrDefaultAsync(r => r.Id == requestId, ct)
            ?? throw new KeyNotFoundException("Özel sipariş talebi bulunamadı.");

        _stateMachine.EnsureValidTransition(req.Status, dto.NewStatus);

        var prevStatus = req.Status;
        req.Status = dto.NewStatus;

        if (dto.NewStatus == CustomOrderStatus.Cancelled)
        {
            foreach (var q in req.Quotes.Where(q => q.Status is QuoteStatus.Draft or QuoteStatus.Sent))
            {
                q.Status = QuoteStatus.Expired;
            }
        }

        _db.CustomOrderStatusHistories.Add(new CustomOrderStatusHistory
        {
            CustomOrderRequestId = req.Id,
            FromStatus = prevStatus,
            ToStatus = dto.NewStatus,
            Note = string.IsNullOrWhiteSpace(dto.Note) ? $"Durum güncellendi: {dto.NewStatus}" : dto.Note.Trim(),
            ActorId = actorId
        });

        await EnqueueCustomerUpdateEmailByUserIdAsync(req.UserId, req.RequestNumber, dto.NewStatus, dto.Note, dto.Locale, ct);
        await _db.SaveChangesAsync(ct);

        return await GetDetailAsync(req.Id, actorId, isAdminOrStaff: true, ct);
    }

    public async Task<CustomOrderDetailDto> CreateOrReviseQuoteAsync(
        Guid requestId,
        CreateCustomOrderQuoteDto dto,
        Guid actorId,
        bool isRevision,
        CancellationToken ct = default)
    {
        var req = await _db.CustomOrderRequests
            .Include(r => r.Quotes)
            .FirstOrDefaultAsync(r => r.Id == requestId, ct)
            ?? throw new KeyNotFoundException("Özel sipariş talebi bulunamadı.");

        if (isRevision && !req.Quotes.Any())
        {
            throw new InvalidOperationException("Revize edilecek mevcut teklif bulunamadı.");
        }

        _stateMachine.EnsureValidTransition(req.Status, CustomOrderStatus.QuoteSent);

        foreach (var existing in req.Quotes.Where(q => q.Status is QuoteStatus.Draft or QuoteStatus.Sent))
        {
            existing.Status = QuoteStatus.Superseded;
        }

        var quoteNumber = await GenerateNextNumberAsync("quote_number_seq", "QTE", ct);
        var quote = new CustomOrderQuote
        {
            CustomOrderRequestId = req.Id,
            QuoteNumber = quoteNumber,
            Amount = decimal.Round(dto.Amount, 2, MidpointRounding.AwayFromZero),
            Currency = "TRY",
            EstimatedProductionDays = dto.EstimatedProductionDays,
            ValidUntil = dto.ValidUntil.ToUniversalTime(),
            Note = dto.Note?.Trim(),
            Status = QuoteStatus.Sent
        };

        _db.CustomOrderQuotes.Add(quote);

        var prevStatus = req.Status;
        req.Status = CustomOrderStatus.QuoteSent;
        _db.CustomOrderStatusHistories.Add(new CustomOrderStatusHistory
        {
            CustomOrderRequestId = req.Id,
            FromStatus = prevStatus,
            ToStatus = CustomOrderStatus.QuoteSent,
            Note = isRevision
                ? $"Teklif revize edildi ({quoteNumber}): {quote.Amount:0.00} TRY"
                : $"Teklif gönderildi ({quoteNumber}): {quote.Amount:0.00} TRY",
            ActorId = actorId
        });

        var locale = NormalizeLocale(dto.Locale);
        if (req.UserId.HasValue)
        {
            var user = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == req.UserId.Value, ct);
            EnqueueCustomerStatusEmail(
                user?.Email,
                user?.FirstName,
                req.RequestNumber,
                isRevision ? "Özel Sipariş Teklifiniz Güncellendi" : "Özel Sipariş Teklifiniz Hazır",
                isRevision ? "Custom Order Quote Updated" : "Your Custom Order Quote Is Ready",
                locale == "en"
                    ? $"Quote {quoteNumber} for request {req.RequestNumber}: {quote.Amount:0.00} {quote.Currency}, estimated production {quote.EstimatedProductionDays} days. Valid until {quote.ValidUntil:yyyy-MM-dd}."
                    : $"{req.RequestNumber} numaralı talebiniz için {quoteNumber} numaralı teklif hazırlandı: {quote.Amount:0.00} {quote.Currency}, tahmini üretim {quote.EstimatedProductionDays} gün. Geçerlilik: {quote.ValidUntil:dd.MM.yyyy}.",
                locale);
        }

        await _db.SaveChangesAsync(ct);
        return await GetDetailAsync(req.Id, actorId, isAdminOrStaff: true, ct);
    }

    public async Task<CustomOrderDetailDto> AddAdminNoteAsync(
        Guid requestId,
        string note,
        Guid actorId,
        CancellationToken ct = default)
    {
        var req = await _db.CustomOrderRequests.FirstOrDefaultAsync(r => r.Id == requestId, ct)
            ?? throw new KeyNotFoundException("Özel sipariş talebi bulunamadı.");

        req.AdminNote = note.Trim();
        _db.CustomOrderStatusHistories.Add(new CustomOrderStatusHistory
        {
            CustomOrderRequestId = req.Id,
            FromStatus = req.Status,
            ToStatus = req.Status,
            Note = $"Yönetici notu: {req.AdminNote}",
            ActorId = actorId
        });

        await _db.SaveChangesAsync(ct);
        return await GetDetailAsync(req.Id, actorId, isAdminOrStaff: true, ct);
    }

    public async Task<int> ExpireOverdueQuotesAsync(CancellationToken ct = default)
    {
        var now = DateTimeOffset.UtcNow;
        var expired = await _db.CustomOrderQuotes
            .Where(q => q.Status == QuoteStatus.Sent && q.ValidUntil <= now)
            .ToListAsync(ct);

        if (expired.Count == 0)
        {
            return 0;
        }

        foreach (var q in expired)
        {
            q.Status = QuoteStatus.Expired;
        }

        await _db.SaveChangesAsync(ct);
        return expired.Count;
    }

    private async Task<string> GenerateNextNumberAsync(string sequenceName, string prefix, CancellationToken ct)
    {
        var conn = _db.Database.GetDbConnection();
        if (conn.State != System.Data.ConnectionState.Open)
        {
            await conn.OpenAsync(ct);
        }

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = $"SELECT nextval('{sequenceName}')";
        var seqObj = await cmd.ExecuteScalarAsync(ct);
        var seq = Convert.ToInt64(seqObj);
        return $"{prefix}-{DateTime.UtcNow:yyyy}-{seq:D5}";
    }

    private async Task EnqueueCustomerUpdateEmailByUserIdAsync(
        Guid? userId,
        string requestNumber,
        CustomOrderStatus newStatus,
        string? note,
        string locale,
        CancellationToken ct)
    {
        if (!userId.HasValue) return;
        var user = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId.Value, ct);
        if (user is null || string.IsNullOrWhiteSpace(user.Email)) return;

        var loc = NormalizeLocale(locale);
        var body = loc == "en"
            ? $"Status of your custom order {requestNumber} changed to {newStatus}." + (string.IsNullOrWhiteSpace(note) ? "" : $" Note: {note}")
            : $"{requestNumber} numaralı özel siparişinizin durumu '{newStatus}' olarak güncellendi." + (string.IsNullOrWhiteSpace(note) ? "" : $" Not: {note}");

        EnqueueCustomerStatusEmail(user.Email, user.FirstName, requestNumber,
            "Özel Sipariş Durum Güncellemesi", "Custom Order Status Update", body, loc);
    }

    private void EnqueueCustomerStatusEmail(
        string? email,
        string? firstName,
        string requestNumber,
        string subjectTr,
        string subjectEn,
        string bodyMessage,
        string locale)
    {
        if (string.IsNullOrWhiteSpace(email)) return;

        var greeting = locale == "en"
            ? $"Hello {WebUtility.HtmlEncode(firstName ?? "Customer")},"
            : $"Merhaba {WebUtility.HtmlEncode(firstName ?? "Değerli Müşterimiz")},";

        var subject = locale == "en"
            ? $"{subjectEn} ({requestNumber}) — Toprak & Sır"
            : $"{subjectTr} ({requestNumber}) — Toprak & Sır";

        var html = $"""
            <h2>{WebUtility.HtmlEncode(locale == "en" ? subjectEn : subjectTr)} — {WebUtility.HtmlEncode(requestNumber)}</h2>
            <p>{greeting}</p>
            <p>{WebUtility.HtmlEncode(bodyMessage)}</p>
            """;

        _db.EmailOutboxes.Add(new EmailOutbox
        {
            ToAddress = email,
            Subject = subject,
            HtmlBody = html,
            PlainTextBody = bodyMessage,
            Locale = locale,
            Status = OutboxStatus.Pending
        });
    }

    private async Task EnqueueAdminNotificationAsync(string requestNumber, string customerIdentifier, string description, CancellationToken ct)
    {
        var adminEmail = await _db.SiteSettings.AsNoTracking()
            .Where(s => s.Key == "AdminNotificationEmail")
            .Select(s => s.Value)
            .FirstOrDefaultAsync(ct);

        if (string.IsNullOrWhiteSpace(adminEmail))
        {
            return;
        }

        var preview = description.Length > 300 ? description[..300] + "..." : description;
        _db.EmailOutboxes.Add(new EmailOutbox
        {
            ToAddress = adminEmail,
            Subject = $"Yeni Özel Sipariş Talebi ({requestNumber})",
            HtmlBody = $"<h2>Yeni Özel Sipariş Talebi: {WebUtility.HtmlEncode(requestNumber)}</h2><p>Müşteri: {WebUtility.HtmlEncode(customerIdentifier)}</p><p>{WebUtility.HtmlEncode(preview)}</p>",
            PlainTextBody = $"Yeni özel sipariş talebi: {requestNumber} | Müşteri: {customerIdentifier}",
            Locale = "tr",
            Status = OutboxStatus.Pending
        });
    }

    private static string NormalizeLocale(string? locale) =>
        string.Equals(locale, "en", StringComparison.OrdinalIgnoreCase) ? "en" : "tr";
}
