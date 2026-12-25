using System.Data;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Seramik.Application.Common.Interfaces;
using Seramik.Application.Modules.GiftCards;
using Seramik.Application.Modules.Orders;
using Seramik.Domain.Modules.GiftCards;
using Seramik.Domain.Modules.Identity;
using Seramik.Domain.Modules.Inventory;
using Seramik.Domain.Modules.Orders;
using Seramik.Domain.Modules.Payments;
using Seramik.Infrastructure.Persistence;

namespace Seramik.Infrastructure.Modules.Orders;

public sealed class OrderService : IOrderService
{
    private readonly AppDbContext _db;
    private readonly IImageStorage _imageStorage;
    private readonly IGiftCardService _giftCardService;

    public OrderService(AppDbContext db, IImageStorage imageStorage, IGiftCardService giftCardService)
    {
        _db = db;
        _imageStorage = imageStorage;
        _giftCardService = giftCardService;
    }

    public async Task<OrderDetailDto> CheckoutAsync(
        Guid? userId,
        string? guestToken,
        CheckoutRequest request,
        string? remoteIp,
        string? userAgent,
        CancellationToken ct = default)
    {
        if (!request.AcceptedDistanceSales || !request.AcceptedPreInformation)
        {
            throw new InvalidOperationException("Mesafeli satış sözleşmesi ve ön bilgilendirme formu onayı zorunludur.");
        }

        var cart = await LoadCartAsync(userId, guestToken, ct)
            ?? throw new InvalidOperationException("Sepetiniz boş.");

        if (cart.Items.Count == 0)
        {
            throw new InvalidOperationException("Sepetiniz boş.");
        }

        var shippingSnap = await ResolveShippingAddressAsync(userId, request, ct);
        var billingSnap = request.BillingSameAsShipping
            ? shippingSnap
            : (request.BillingAddress ?? throw new InvalidOperationException("Fatura adresi zorunludur."));

        var now = DateTimeOffset.UtcNow;
        var legalVersion = await GetSettingAsync("LegalDocumentVersion", "2026.1", ct);
        var paymentWindowMin = await GetIntSettingAsync("PaymentWindowMinutes", 30, ct);
        var paymentExpiresAt = now.AddMinutes(paymentWindowMin);

        var productIds = cart.Items.Select(i => i.ProductId).Distinct().ToList();
        var products = await _db.Products
            .Where(p => productIds.Contains(p.Id) && p.IsActive)
            .Include(p => p.Translations)
            .Include(p => p.Variants)
            .Include(p => p.Images)
            .ToDictionaryAsync(p => p.Id, ct);

        await using var tx = await _db.Database.BeginTransactionAsync(ct);

        var orderNumber = await GenerateOrderNumberAsync(now.Year, ct);
        var orderItems = new List<OrderItem>();
        decimal subtotal = 0m;

        foreach (var item in cart.Items)
        {
            if (!products.TryGetValue(item.ProductId, out var product))
            {
                throw new InvalidOperationException("Sepetteki ürünlerden biri artık satışta değil.");
            }

            var variant = item.ProductVariantId.HasValue
                ? product.Variants.FirstOrDefault(v => v.Id == item.ProductVariantId.Value && v.IsActive)
                : null;

            if (item.ProductVariantId.HasValue && variant is null)
            {
                throw new InvalidOperationException("Seçili ürün varyasyonu artık mevcut değil.");
            }

            if (!product.PreOrderEnabled)
            {
                var stockItem = await _db.StockItems.FirstOrDefaultAsync(
                    s => s.ProductId == product.Id && s.ProductVariantId == item.ProductVariantId,
                    ct) ?? throw new InvalidOperationException("Ürün stok kaydı bulunamadı.");

                var activeRes = await _db.StockReservations.FirstOrDefaultAsync(
                    r => r.CartId == cart.Id &&
                         r.StockItemId == stockItem.Id &&
                         r.Status == StockReservationStatus.Active &&
                         r.ExpiresAt >= now,
                    ct);

                if (activeRes is not null && activeRes.Quantity >= item.Quantity)
                {
                    activeRes.ExpiresAt = paymentExpiresAt;
                }
                else
                {
                    var rows = await _db.Database.ExecuteSqlInterpolatedAsync(
                        $"UPDATE stock_items SET quantity_reserved = quantity_reserved + {item.Quantity}, updated_at = {now} WHERE id = {stockItem.Id} AND quantity_on_hand - quantity_reserved >= {item.Quantity}",
                        ct);
                    if (rows == 0)
                    {
                        throw new InvalidOperationException("Sepetteki ürünlerden biri için yeterli stok kalmadı.");
                    }

                    activeRes = new StockReservation
                    {
                        StockItemId = stockItem.Id,
                        CartId = cart.Id,
                        Quantity = item.Quantity,
                        IsExclusive = product.ProductType == Domain.Modules.Catalog.ProductType.Unique,
                        Status = StockReservationStatus.Active,
                        ExpiresAt = paymentExpiresAt
                    };
                    _db.StockReservations.Add(activeRes);
                }
            }

            var unitPrice = variant?.Price ?? product.BasePrice;
            var lineTotal = unitPrice * item.Quantity;
            subtotal += lineTotal;

            var tr = (request.Locale == "en"
                ? product.Translations.FirstOrDefault(t => t.Locale == "en" && !string.IsNullOrWhiteSpace(t.Name))
                : null) ?? product.Translations.FirstOrDefault(t => t.Locale == "tr") ?? product.Translations.FirstOrDefault();

            var primaryImg = product.Images.OrderByDescending(i => i.IsPrimary).ThenBy(i => i.SortOrder).FirstOrDefault();

            orderItems.Add(new OrderItem
            {
                ItemKind = OrderItemKind.Product,
                ProductId = product.Id,
                ProductVariantId = item.ProductVariantId,
                ProductNameSnapshot = tr?.Name ?? "Seramik Ürün",
                VariantNameSnapshot = variant is null ? null : $"{variant.OptionName}: {variant.OptionValue}",
                ImageUrlSnapshot = primaryImg is null ? null : _imageStorage.GetUrl(primaryImg.StorageKey, ImageSize.Small),
                UnitPriceSnapshot = unitPrice,
                Currency = "TRY",
                Quantity = item.Quantity,
                TotalPrice = lineTotal
            });
        }

        var (flatRate, threshold) = await GetShippingSettingsAsync(ct);
        var shippingCost = subtotal >= threshold ? 0m : flatRate;

        // İndirim kodu uygulama
        decimal discountAmount = 0m;
        DiscountCode? appliedDiscount = null;
        if (!string.IsNullOrWhiteSpace(request.DiscountCode))
        {
            var codeNorm = request.DiscountCode.Trim().ToUpperInvariant();
            appliedDiscount = await _db.DiscountCodes.FirstOrDefaultAsync(d => d.Code == codeNorm, ct)
                ?? throw new InvalidOperationException("Geçersiz indirim kodu.");

            if (!appliedDiscount.IsActive)
                throw new InvalidOperationException("İndirim kodu aktif değil.");
            if (appliedDiscount.ValidFrom.HasValue && appliedDiscount.ValidFrom.Value > now)
                throw new InvalidOperationException("İndirim kodu henüz başlamadı.");
            if (appliedDiscount.ValidUntil.HasValue && appliedDiscount.ValidUntil.Value < now)
                throw new InvalidOperationException("İndirim kodunun süresi dolmuş.");
            if (appliedDiscount.MinOrderAmount.HasValue && subtotal < appliedDiscount.MinOrderAmount.Value)
                throw new InvalidOperationException($"İndirim kodu için minimum tutar {appliedDiscount.MinOrderAmount.Value:N2} TRY olmalıdır.");

            var incRows = await _db.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE discount_codes SET usage_count = usage_count + 1, updated_at = {now} WHERE id = {appliedDiscount.Id} AND (max_usage_count IS NULL OR usage_count < max_usage_count)",
                ct);
            if (incRows == 0)
                throw new InvalidOperationException("İndirim kodu kullanım limitine ulaştı.");

            discountAmount = appliedDiscount.DiscountType == DiscountType.Percentage
                ? Math.Round(subtotal * appliedDiscount.Value / 100m, 2)
                : Math.Min(subtotal, appliedDiscount.Value);
        }

        // Hediye çeki uygulama
        decimal giftCardAmount = 0m;
        GiftCard? appliedGiftCard = null;
        decimal giftCardBalanceAfter = 0m;
        if (!string.IsNullOrWhiteSpace(request.GiftCardCode))
        {
            var hash = _giftCardService.ComputeCodeHash(request.GiftCardCode);
            appliedGiftCard = await _db.GiftCards.FirstOrDefaultAsync(g => g.CodeHash == hash, ct)
                ?? throw new InvalidOperationException("Geçersiz hediye çeki kodu.");

            if (!appliedGiftCard.IsActive || appliedGiftCard.Status != GiftCardStatus.Active ||
                (appliedGiftCard.ExpiresAt.HasValue && appliedGiftCard.ExpiresAt.Value < now) ||
                appliedGiftCard.CurrentBalance <= 0m)
            {
                throw new InvalidOperationException("Hediye çeki kullanılamaz veya süresi dolmuş.");
            }

            var remainingAfterDiscount = Math.Max(0m, subtotal + shippingCost - discountAmount);
            giftCardAmount = Math.Min(remainingAfterDiscount, appliedGiftCard.CurrentBalance);

            if (giftCardAmount > 0m)
            {
                var debitRows = await _db.Database.ExecuteSqlInterpolatedAsync(
                    $"UPDATE gift_cards SET current_balance = current_balance - {giftCardAmount}, status = CASE WHEN current_balance - {giftCardAmount} = 0 THEN 'Redeemed' ELSE status END, updated_at = {now} WHERE id = {appliedGiftCard.Id} AND current_balance >= {giftCardAmount} AND status = 'Active'",
                    ct);
                if (debitRows == 0)
                    throw new InvalidOperationException("Hediye çeki bakiyesi yetersiz veya eşzamanlı olarak kullanıldı.");

                giftCardBalanceAfter = appliedGiftCard.CurrentBalance - giftCardAmount;
            }
        }

        var totalAmount = Math.Max(0m, subtotal + shippingCost - discountAmount - giftCardAmount);
        var initialOrderStatus = totalAmount == 0m ? OrderStatus.Processing : OrderStatus.PendingPayment;

        var order = new Order
        {
            UserId = userId,
            OrderNumber = orderNumber,
            Status = initialOrderStatus,
            ContactEmail = request.ContactEmail.Trim(),
            ContactPhone = request.ContactPhone.Trim(),
            Subtotal = subtotal,
            ShippingCost = shippingCost,
            DiscountAmount = discountAmount,
            GiftCardAmount = giftCardAmount,
            TotalAmount = totalAmount,
            Currency = "TRY",
            IsGiftWrapped = request.IsGiftWrapped,
            GiftNote = request.GiftNote?.Trim(),
            LegalConsentAcceptedAt = now,
            LegalDocumentVersion = legalVersion,
            ShippingFirstName = shippingSnap.FirstName.Trim(),
            ShippingLastName = shippingSnap.LastName.Trim(),
            ShippingPhone = shippingSnap.Phone.Trim(),
            ShippingAddressLine1 = shippingSnap.AddressLine1.Trim(),
            ShippingAddressLine2 = shippingSnap.AddressLine2?.Trim(),
            ShippingCity = shippingSnap.City.Trim(),
            ShippingDistrict = shippingSnap.District.Trim(),
            ShippingPostalCode = shippingSnap.PostalCode?.Trim(),
            ShippingCountry = "Türkiye",
            BillingFirstName = billingSnap.FirstName.Trim(),
            BillingLastName = billingSnap.LastName.Trim(),
            BillingPhone = billingSnap.Phone.Trim(),
            BillingAddressLine1 = billingSnap.AddressLine1.Trim(),
            BillingAddressLine2 = billingSnap.AddressLine2?.Trim(),
            BillingCity = billingSnap.City.Trim(),
            BillingDistrict = billingSnap.District.Trim(),
            BillingPostalCode = billingSnap.PostalCode?.Trim(),
            BillingCountry = "Türkiye",
            Items = orderItems,
            StatusHistory =
            {
                new OrderStatusHistory
                {
                    FromStatus = OrderStatus.PendingPayment,
                    ToStatus = OrderStatus.PendingPayment,
                    Note = "Sipariş oluşturuldu",
                    ActorId = userId
                }
            }
        };

        _db.Orders.Add(order);

        if (appliedDiscount is not null && discountAmount > 0m)
        {
            _db.DiscountRedemptions.Add(new DiscountRedemption
            {
                DiscountCodeId = appliedDiscount.Id,
                OrderId = order.Id,
                UserId = userId,
                DiscountAmount = discountAmount
            });
        }

        if (appliedGiftCard is not null && giftCardAmount > 0m)
        {
            _db.GiftCardTransactions.Add(new GiftCardTransaction
            {
                GiftCardId = appliedGiftCard.Id,
                OrderId = order.Id,
                TransactionType = GiftCardTransactionType.Debit,
                Amount = giftCardAmount,
                BalanceAfter = giftCardBalanceAfter
            });
        }

        await _db.SaveChangesAsync(ct);

        // Aktif sepet rezervasyonlarını siparişe bağla
        await _db.StockReservations
            .Where(r => r.CartId == cart.Id && r.Status == StockReservationStatus.Active)
            .ExecuteUpdateAsync(s => s
                .SetProperty(r => r.OrderId, order.Id)
                .SetProperty(r => r.ExpiresAt, paymentExpiresAt), ct);

        if (userId.HasValue)
        {
            _db.ConsentRecords.AddRange(
                new ConsentRecord
                {
                    UserId = userId.Value,
                    ConsentType = ConsentType.DistanceSales,
                    ConsentVersion = legalVersion,
                    IsGranted = true,
                    IpAddress = remoteIp,
                    UserAgent = userAgent
                },
                new ConsentRecord
                {
                    UserId = userId.Value,
                    ConsentType = ConsentType.PreInformation,
                    ConsentVersion = legalVersion,
                    IsGranted = true,
                    IpAddress = remoteIp,
                    UserAgent = userAgent
                });
        }

        _db.CartItems.RemoveRange(cart.Items);
        await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return MapDetail(order);
    }

    public async Task<IReadOnlyList<OrderSummaryDto>> GetMyOrdersAsync(Guid userId, CancellationToken ct = default)
    {
        return await _db.Orders
            .AsNoTracking()
            .Where(o => o.UserId == userId)
            .OrderByDescending(o => o.CreatedAt)
            .Select(o => new OrderSummaryDto(
                o.Id, o.OrderNumber, o.Status, o.Subtotal, o.ShippingCost, o.TotalAmount, o.Currency, o.CreatedAt))
            .ToListAsync(ct);
    }

    public async Task<OrderDetailDto?> GetOrderByNumberAsync(
        string orderNumber,
        Guid? userId,
        string? guestEmail,
        CancellationToken ct = default)
    {
        var order = await _db.Orders
            .AsNoTracking()
            .Include(o => o.Items)
            .FirstOrDefaultAsync(o => o.OrderNumber == orderNumber, ct);

        if (order is null)
        {
            return null;
        }

        if (!HasOrderAccess(order, userId, guestEmail))
        {
            return null;
        }

        return MapDetail(order);
    }

    public async Task CancelPendingOrderAsync(
        string orderNumber,
        Guid? userId,
        string? guestEmail,
        CancellationToken ct = default)
    {
        var order = await _db.Orders
            .Include(o => o.StatusHistory)
            .FirstOrDefaultAsync(o => o.OrderNumber == orderNumber, ct)
            ?? throw new KeyNotFoundException("Sipariş bulunamadı.");

        if (!HasOrderAccess(order, userId, guestEmail))
        {
            throw new KeyNotFoundException("Sipariş bulunamadı.");
        }

        if (order.Status is not (OrderStatus.PendingPayment or OrderStatus.PaymentFailed))
        {
            throw new InvalidOperationException("Yalnızca ödeme bekleyen veya başarısız siparişler iptal edilebilir.");
        }

        var now = DateTimeOffset.UtcNow;
        await using var tx = await _db.Database.BeginTransactionAsync(ct);

        var prevStatus = order.Status;
        order.Status = OrderStatus.Cancelled;
        _db.OrderStatusHistories.Add(new OrderStatusHistory
        {
            OrderId = order.Id,
            FromStatus = prevStatus,
            ToStatus = OrderStatus.Cancelled,
            Note = "Müşteri tarafından iptal edildi",
            ActorId = userId
        });

        var activeReservations = await _db.StockReservations
            .Where(r => r.OrderId == order.Id && r.Status == StockReservationStatus.Active)
            .ToListAsync(ct);

        foreach (var res in activeReservations)
        {
            res.Status = StockReservationStatus.Released;
            await _db.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE stock_items SET quantity_reserved = GREATEST(0, quantity_reserved - {res.Quantity}), updated_at = {now} WHERE id = {res.StockItemId}",
                ct);

            _db.StockMovements.Add(new StockMovement
            {
                StockItemId = res.StockItemId,
                MovementType = StockMovementType.Released,
                Quantity = res.Quantity,
                ReferenceId = order.Id,
                ReferenceType = "OrderCancelled",
                ActorId = userId
            });
        }

        await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    public async Task<Guid> RequestRefundAsync(
        string orderNumber,
        Guid? userId,
        RequestOrderRefundRequest request,
        CancellationToken ct = default)
    {
        var order = await _db.Orders
            .FirstOrDefaultAsync(o => o.OrderNumber == orderNumber, ct)
            ?? throw new KeyNotFoundException("Sipariş bulunamadı.");

        if (!HasOrderAccess(order, userId, request.GuestEmail))
        {
            throw new KeyNotFoundException("Sipariş bulunamadı.");
        }

        if (order.Status is not (OrderStatus.Processing or OrderStatus.InProduction or OrderStatus.Shipped or OrderStatus.Delivered))
        {
            throw new InvalidOperationException("Bu sipariş durumu için iade talebi oluşturulamaz.");
        }

        var payment = await _db.Payments
            .Include(p => p.Refunds)
            .FirstOrDefaultAsync(p => p.OrderId == order.Id &&
                (p.Status == PaymentStatus.Paid || p.Status == PaymentStatus.PartiallyRefunded), ct)
            ?? throw new InvalidOperationException("Bu sipariş için ödenmiş bir ödeme kaydı bulunamadı.");

        if (payment.Refunds.Any(r => r.Status is RefundStatus.Requested or RefundStatus.Pending))
        {
            throw new InvalidOperationException("Bu sipariş için zaten bekleyen bir iade talebiniz var.");
        }

        var alreadyRefunded = payment.Refunds
            .Where(r => r.Status == RefundStatus.Success)
            .Sum(r => r.Amount);
        var remaining = payment.Amount - alreadyRefunded;
        if (remaining <= 0m)
        {
            throw new InvalidOperationException("Bu ödeme tutarının tamamı iade edilmiş.");
        }

        var reason = request.Reason.Trim();
        var refund = new PaymentRefund
        {
            PaymentId = payment.Id,
            Amount = remaining,
            Status = RefundStatus.Requested,
            Reason = reason,
            RequestedByUserId = userId
        };
        _db.PaymentRefunds.Add(refund);

        _db.OrderStatusHistories.Add(new OrderStatusHistory
        {
            OrderId = order.Id,
            FromStatus = order.Status,
            ToStatus = order.Status,
            Note = $"Müşteri iade talebi oluşturdu: {reason}",
            ActorId = userId
        });

        await _db.SaveChangesAsync(ct);
        return refund.Id;
    }

    // --- Helpers ---

    private static bool HasOrderAccess(Order order, Guid? userId, string? guestEmail)
    {
        if (userId.HasValue && order.UserId == userId.Value)
        {
            return true;
        }

        if (!string.IsNullOrWhiteSpace(guestEmail) &&
            string.Equals(order.ContactEmail, guestEmail.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return false;
    }

    private async Task<Domain.Modules.Cart.Cart?> LoadCartAsync(Guid? userId, string? guestToken, CancellationToken ct)
    {
        if (userId.HasValue)
        {
            return await _db.Carts.Include(c => c.Items).FirstOrDefaultAsync(c => c.UserId == userId.Value, ct);
        }
        if (!string.IsNullOrWhiteSpace(guestToken))
        {
            return await _db.Carts.Include(c => c.Items).FirstOrDefaultAsync(c => c.GuestToken == guestToken, ct);
        }
        return null;
    }

    private async Task<AddressSnapshotInput> ResolveShippingAddressAsync(Guid? userId, CheckoutRequest request, CancellationToken ct)
    {
        if (request.ShippingAddressId.HasValue)
        {
            if (!userId.HasValue)
            {
                throw new InvalidOperationException("Kayıtlı adres seçimi için giriş yapmalısınız.");
            }

            var addr = await _db.Addresses.AsNoTracking()
                .FirstOrDefaultAsync(a => a.Id == request.ShippingAddressId.Value && a.UserId == userId.Value, ct)
                ?? throw new KeyNotFoundException("Seçilen teslimat adresi bulunamadı.");

            return new AddressSnapshotInput(
                addr.FirstName, addr.LastName, addr.Phone, addr.AddressLine1,
                addr.AddressLine2, addr.City, addr.District, addr.PostalCode);
        }

        return request.ShippingAddress ?? throw new InvalidOperationException("Teslimat adresi zorunludur.");
    }

    private async Task<string> GenerateOrderNumberAsync(int year, CancellationToken ct)
    {
        var conn = _db.Database.GetDbConnection();
        if (conn.State != ConnectionState.Open)
        {
            await conn.OpenAsync(ct);
        }

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT nextval('order_number_seq')";
        var seqVal = Convert.ToInt64(await cmd.ExecuteScalarAsync(ct));
        return $"SRM-{year}-{seqVal:D5}";
    }

    private async Task<string> GetSettingAsync(string key, string fallback, CancellationToken ct)
    {
        var val = await _db.SiteSettings.AsNoTracking()
            .Where(s => s.Key == key)
            .Select(s => s.Value)
            .FirstOrDefaultAsync(ct);
        return string.IsNullOrWhiteSpace(val) ? fallback : val;
    }

    private async Task<int> GetIntSettingAsync(string key, int fallback, CancellationToken ct)
    {
        var val = await GetSettingAsync(key, fallback.ToString(), ct);
        return int.TryParse(val, out var parsed) && parsed > 0 ? parsed : fallback;
    }

    private async Task<(decimal flatRate, decimal threshold)> GetShippingSettingsAsync(CancellationToken ct)
    {
        var settings = await _db.SiteSettings.AsNoTracking()
            .Where(s => s.Key == "ShippingFlatRate" || s.Key == "FreeShippingThreshold")
            .ToDictionaryAsync(s => s.Key, s => s.Value, ct);

        var flatRate = settings.TryGetValue("ShippingFlatRate", out var f) &&
                       decimal.TryParse(f, NumberStyles.Any, CultureInfo.InvariantCulture, out var parsedFlat)
            ? parsedFlat
            : 85.00m;

        var threshold = settings.TryGetValue("FreeShippingThreshold", out var t) &&
                        decimal.TryParse(t, NumberStyles.Any, CultureInfo.InvariantCulture, out var parsedThreshold)
            ? parsedThreshold
            : 1500.00m;

        return (flatRate, threshold);
    }

    private static OrderDetailDto MapDetail(Order order) =>
        new(
            order.Id,
            order.OrderNumber,
            order.Status,
            order.ContactEmail,
            order.ContactPhone,
            order.Subtotal,
            order.ShippingCost,
            order.DiscountAmount,
            order.GiftCardAmount,
            order.TotalAmount,
            order.Currency,
            order.IsGiftWrapped,
            order.GiftNote,
            order.LegalConsentAcceptedAt,
            order.LegalDocumentVersion,
            new AddressSnapshotInput(
                order.ShippingFirstName, order.ShippingLastName, order.ShippingPhone,
                order.ShippingAddressLine1, order.ShippingAddressLine2,
                order.ShippingCity, order.ShippingDistrict, order.ShippingPostalCode),
            new AddressSnapshotInput(
                order.BillingFirstName, order.BillingLastName, order.BillingPhone,
                order.BillingAddressLine1, order.BillingAddressLine2,
                order.BillingCity, order.BillingDistrict, order.BillingPostalCode),
            order.Items.Select(i => new OrderItemDto(
                i.Id, i.ProductNameSnapshot, i.VariantNameSnapshot, i.ImageUrlSnapshot,
                i.UnitPriceSnapshot, i.Quantity, i.TotalPrice, i.Currency)).ToList(),
            order.CreatedAt);
}
