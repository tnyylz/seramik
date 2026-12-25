using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Seramik.Application.Modules.CustomOrders;
using Seramik.Application.Modules.GiftCards;
using Seramik.Application.Modules.Payments;
using Seramik.Domain.Modules.Bookings;
using Seramik.Domain.Modules.CustomOrders;
using Seramik.Domain.Modules.Inventory;
using Seramik.Domain.Modules.Notifications;
using Seramik.Domain.Modules.Orders;
using Seramik.Domain.Modules.Payments;
using Seramik.Infrastructure.Modules.Bookings;
using Seramik.Infrastructure.Persistence;

namespace Seramik.Infrastructure.Modules.Payments;

public sealed class PaymentService : IPaymentService
{
    private static readonly TimeZoneInfo IstanbulTz = ResolveIstanbulTimeZone();

    private readonly AppDbContext _db;
    private readonly IPaymentGateway _gateway;
    private readonly ICustomOrderStateMachine _customOrderStateMachine;
    private readonly IGiftCardService _giftCardService;
    private readonly IConfiguration _configuration;
    private readonly ILogger<PaymentService> _logger;

    public PaymentService(
        AppDbContext db,
        IPaymentGateway gateway,
        ICustomOrderStateMachine customOrderStateMachine,
        IGiftCardService giftCardService,
        IConfiguration configuration,
        ILogger<PaymentService> logger)
    {
        _db = db;
        _gateway = gateway;
        _customOrderStateMachine = customOrderStateMachine;
        _giftCardService = giftCardService;
        _configuration = configuration;
        _logger = logger;
    }

    public async Task<InitializeIyzicoResponse> InitializeIyzicoAsync(
        InitializeIyzicoRequest request,
        Guid? userId,
        string? remoteIp,
        CancellationToken ct = default)
    {
        if (!string.IsNullOrWhiteSpace(request.BookingReferenceCode))
        {
            return await InitializeForBookingAsync(request, userId, remoteIp, ct);
        }

        var orderNumber = request.OrderNumber?.Trim()
            ?? throw new InvalidOperationException("Sipariş numarası veya randevu referansı gereklidir.");

        var order = await _db.Orders
            .Include(o => o.Items)
            .FirstOrDefaultAsync(o => o.OrderNumber == orderNumber, ct)
            ?? throw new KeyNotFoundException("Sipariş bulunamadı.");

        var hasAccess = (userId.HasValue && order.UserId == userId.Value) ||
                        (!string.IsNullOrWhiteSpace(request.GuestEmail) &&
                         string.Equals(order.ContactEmail, request.GuestEmail.Trim(), StringComparison.OrdinalIgnoreCase));
        if (!hasAccess)
        {
            throw new KeyNotFoundException("Sipariş bulunamadı.");
        }

        if (order.Status is not (OrderStatus.PendingPayment or OrderStatus.PaymentFailed))
        {
            throw new InvalidOperationException("Bu sipariş için ödeme başlatılamaz.");
        }

        var now = DateTimeOffset.UtcNow;
        var paymentWindow = await GetPaymentWindowMinutesAsync(ct);

        await _db.StockReservations
            .Where(r => r.OrderId == order.Id && r.Status == StockReservationStatus.Active)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.ExpiresAt, now.AddMinutes(paymentWindow)), ct);

        var conversationId = Guid.NewGuid().ToString("N");
        var payment = new Payment
        {
            OrderId = order.Id,
            Amount = order.TotalAmount,
            Currency = order.Currency,
            Status = PaymentStatus.Pending,
            Provider = "iyzico",
            ConversationId = conversationId
        };

        _db.Payments.Add(payment);
        await _db.SaveChangesAsync(ct);

        var basketItems = order.Items.Select(i => new GatewayBasketItem(
            i.Id.ToString("N"),
            i.ProductNameSnapshot,
            "Seramik",
            i.TotalPrice)).ToList();

        if (order.ShippingCost > 0)
        {
            basketItems.Add(new GatewayBasketItem("SHIPPING", "Kargo Ücreti", "Kargo", order.ShippingCost));
        }

        var callbackUrl = _configuration["Iyzico:CallbackUrl"] ?? string.Empty;
        var initResult = await _gateway.InitializeCheckoutFormAsync(new GatewayInitializeRequest(
            conversationId,
            order.TotalAmount,
            order.TotalAmount,
            order.Currency,
            order.OrderNumber,
            callbackUrl,
            request.Locale,
            new GatewayBuyerInfo(
                (order.UserId ?? order.Id).ToString("N"),
                order.ShippingFirstName,
                order.ShippingLastName,
                order.ContactEmail,
                order.ContactPhone,
                order.ShippingCity,
                order.ShippingCountry,
                order.ShippingAddressLine1,
                remoteIp ?? "127.0.0.1"),
            basketItems), ct);

        _db.PaymentEvents.Add(new PaymentEvent
        {
            PaymentId = payment.Id,
            EventType = "InitializeCheckoutForm",
            RawPayload = initResult.RawResponse,
            RemoteIp = remoteIp,
            ProcessedAt = DateTimeOffset.UtcNow
        });

        if (!initResult.Succeeded || string.IsNullOrWhiteSpace(initResult.Token) || string.IsNullOrWhiteSpace(initResult.PaymentPageUrl))
        {
            payment.Status = PaymentStatus.Failed;
            payment.FailureReason = initResult.ErrorMessage ?? "iyzico başlatma hatası";
            await _db.SaveChangesAsync(ct);
            throw new InvalidOperationException(initResult.ErrorMessage ?? "Ödeme sayfası başlatılamadı.");
        }

        payment.IyzicoToken = initResult.Token;
        await _db.SaveChangesAsync(ct);

        return new InitializeIyzicoResponse(order.OrderNumber, initResult.Token, initResult.PaymentPageUrl);
    }

    private async Task<InitializeIyzicoResponse> InitializeForBookingAsync(
        InitializeIyzicoRequest request,
        Guid? userId,
        string? remoteIp,
        CancellationToken ct)
    {
        var refCode = request.BookingReferenceCode!.Trim();
        var booking = await _db.Bookings
            .Include(b => b.Session)
                .ThenInclude(s => s.Location)
            .Include(b => b.Session)
                .ThenInclude(s => s.Service)
                    .ThenInclude(srv => srv.Translations)
            .FirstOrDefaultAsync(b => b.ReferenceCode == refCode, ct)
            ?? throw new KeyNotFoundException("Randevu bulunamadı.");

        var hasAccess = (userId.HasValue && booking.UserId == userId.Value) ||
                        (!string.IsNullOrWhiteSpace(request.GuestEmail) &&
                         string.Equals(booking.ContactEmail, request.GuestEmail.Trim(), StringComparison.OrdinalIgnoreCase));
        if (!hasAccess)
        {
            throw new KeyNotFoundException("Randevu bulunamadı.");
        }

        if (booking.Status != BookingStatus.PendingPayment || booking.PaymentModeSnapshot == BookingPaymentMode.None)
        {
            throw new InvalidOperationException("Bu randevu için online ödeme başlatılamaz.");
        }

        var payableAmount = booking.PaymentModeSnapshot == BookingPaymentMode.Deposit
            ? (booking.DepositAmountSnapshot ?? booking.PriceSnapshot)
            : booking.PriceSnapshot;

        if (payableAmount <= 0m)
        {
            throw new InvalidOperationException("Ödenecek tutar sıfırdan büyük olmalıdır.");
        }

        var now = DateTimeOffset.UtcNow;
        var paymentWindow = await GetPaymentWindowMinutesAsync(ct);
        booking.ExpiresAt = now.AddMinutes(paymentWindow);

        var conversationId = Guid.NewGuid().ToString("N");
        var payment = new Payment
        {
            BookingId = booking.Id,
            Amount = payableAmount,
            Currency = booking.Currency,
            Status = PaymentStatus.Pending,
            Provider = "iyzico",
            ConversationId = conversationId
        };

        _db.Payments.Add(payment);
        await _db.SaveChangesAsync(ct);

        var nameParts = booking.ContactName.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
        var firstName = nameParts.Length > 0 ? nameParts[0] : "Misafir";
        var lastName = nameParts.Length > 1 ? nameParts[1] : "Müşteri";
        var serviceName = booking.Session.Service.Translations.FirstOrDefault(t => t.Locale == request.Locale)?.Name
            ?? booking.Session.Service.Translations.FirstOrDefault()?.Name
            ?? "Atölye Randevusu";

        var itemLabel = booking.PaymentModeSnapshot == BookingPaymentMode.Deposit
            ? $"{serviceName} (Kapora - {booking.PartySize} kişi)"
            : $"{serviceName} ({booking.PartySize} kişi)";

        var callbackUrl = _configuration["Iyzico:CallbackUrl"] ?? string.Empty;
        var initResult = await _gateway.InitializeCheckoutFormAsync(new GatewayInitializeRequest(
            conversationId,
            payableAmount,
            payableAmount,
            booking.Currency,
            booking.ReferenceCode,
            callbackUrl,
            request.Locale,
            new GatewayBuyerInfo(
                (booking.UserId ?? booking.Id).ToString("N"),
                firstName,
                lastName,
                booking.ContactEmail,
                booking.ContactPhone,
                booking.Session.Location?.City ?? "İstanbul",
                "Türkiye",
                booking.Session.Location?.Address ?? "Moda Seramik Atölyesi",
                remoteIp ?? "127.0.0.1"),
            [new GatewayBasketItem(booking.Id.ToString("N"), itemLabel, "Atölye", payableAmount)]), ct);

        _db.PaymentEvents.Add(new PaymentEvent
        {
            PaymentId = payment.Id,
            EventType = "InitializeCheckoutForm",
            RawPayload = initResult.RawResponse,
            RemoteIp = remoteIp,
            ProcessedAt = DateTimeOffset.UtcNow
        });

        if (!initResult.Succeeded || string.IsNullOrWhiteSpace(initResult.Token) || string.IsNullOrWhiteSpace(initResult.PaymentPageUrl))
        {
            payment.Status = PaymentStatus.Failed;
            payment.FailureReason = initResult.ErrorMessage ?? "iyzico başlatma hatası";
            await _db.SaveChangesAsync(ct);
            throw new InvalidOperationException(initResult.ErrorMessage ?? "Ödeme sayfası başlatılamadı.");
        }

        payment.IyzicoToken = initResult.Token;
        await _db.SaveChangesAsync(ct);

        return new InitializeIyzicoResponse(booking.ReferenceCode, initResult.Token, initResult.PaymentPageUrl);
    }

    public async Task<PaymentCallbackResult> HandleIyzicoCallbackAsync(
        string token,
        string? remoteIp,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            throw new InvalidOperationException("Geçersiz ödeme belirteci.");
        }

        var payment = await _db.Payments
            .FirstOrDefaultAsync(p => p.IyzicoToken == token, ct)
            ?? throw new KeyNotFoundException("Ödeme kaydı bulunamadı.");

        if (payment.BookingId.HasValue)
        {
            return await HandleBookingCallbackAsync(payment, token, remoteIp, ct);
        }

        var order = await _db.Orders
            .Include(o => o.Items)
            .Include(o => o.StatusHistory)
            .FirstOrDefaultAsync(o => o.Id == payment.OrderId, ct)
            ?? throw new KeyNotFoundException("Sipariş bulunamadı.");

        if (payment.Status == PaymentStatus.Paid)
        {
            return new PaymentCallbackResult(true, "order", order.OrderNumber, "tr");
        }

        var retrieve = await _gateway.RetrieveCheckoutFormAsync(token, payment.ConversationId, ct);

        _db.PaymentEvents.Add(new PaymentEvent
        {
            PaymentId = payment.Id,
            EventType = "RetrieveCheckoutForm",
            RawPayload = retrieve.RawResponse,
            RemoteIp = remoteIp,
            ProcessedAt = DateTimeOffset.UtcNow
        });

        var isValidPayment =
            retrieve.Succeeded &&
            string.Equals(retrieve.PaymentStatus, "SUCCESS", StringComparison.OrdinalIgnoreCase) &&
            string.Equals(retrieve.ConversationId, payment.ConversationId, StringComparison.Ordinal) &&
            string.Equals(retrieve.Currency, order.Currency, StringComparison.OrdinalIgnoreCase) &&
            retrieve.PaidPrice == order.TotalAmount;

        await using var tx = await _db.Database.BeginTransactionAsync(ct);

        if (isValidPayment)
        {
            var now = DateTimeOffset.UtcNow;
            var claimed = await _db.Payments
                .Where(p => p.Id == payment.Id && p.Status != PaymentStatus.Paid)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(p => p.Status, PaymentStatus.Paid)
                    .SetProperty(p => p.IyzicoPaymentId, retrieve.IyzicoPaymentId)
                    .SetProperty(p => p.PaidAt, now), ct);

            if (claimed == 0)
            {
                await tx.RollbackAsync(ct);
                return new PaymentCallbackResult(true, "order", order.OrderNumber, "tr");
            }

            var prevStatus = order.Status;
            order.Status = OrderStatus.Processing;
            _db.OrderStatusHistories.Add(new OrderStatusHistory
            {
                OrderId = order.Id,
                FromStatus = prevStatus,
                ToStatus = OrderStatus.Processing,
                Note = "Ödeme iyzico üzerinden doğrulandı"
            });

            // Siparişte satın alınan hediye çeklerini aktifleştir ve e-posta gönder
            await _giftCardService.ActivateOrderGiftCardsAsync(order.Id, ct);

            // Kişiye özel sipariş ödemesiyse talep durumunu Paid'e geçir
            if (order.CustomOrderRequestId.HasValue)
            {
                var customReq = await _db.CustomOrderRequests
                    .FirstOrDefaultAsync(r => r.Id == order.CustomOrderRequestId.Value, ct);
                if (customReq is not null && _customOrderStateMachine.CanTransition(customReq.Status, CustomOrderStatus.Paid))
                {
                    var prevCustom = customReq.Status;
                    customReq.Status = CustomOrderStatus.Paid;
                    _db.CustomOrderStatusHistories.Add(new CustomOrderStatusHistory
                    {
                        CustomOrderRequestId = customReq.Id,
                        FromStatus = prevCustom,
                        ToStatus = CustomOrderStatus.Paid,
                        Note = $"Sipariş ({order.OrderNumber}) ödemesi doğrulandı."
                    });
                }
            }

            var activeRes = await _db.StockReservations
                .Where(r => r.OrderId == order.Id && r.Status == StockReservationStatus.Active)
                .ToListAsync(ct);

            foreach (var res in activeRes)
            {
                res.Status = StockReservationStatus.Consumed;
                await _db.Database.ExecuteSqlInterpolatedAsync(
                    $"UPDATE stock_items SET quantity_on_hand = quantity_on_hand - {res.Quantity}, quantity_reserved = GREATEST(0, quantity_reserved - {res.Quantity}), updated_at = {now} WHERE id = {res.StockItemId}",
                    ct);

                _db.StockMovements.Add(new StockMovement
                {
                    StockItemId = res.StockItemId,
                    MovementType = StockMovementType.Sale,
                    Quantity = -res.Quantity,
                    ReferenceId = order.Id,
                    ReferenceType = "Order",
                    Note = $"Sipariş satışı: {order.OrderNumber}"
                });
            }

            EnqueueOrderConfirmedEmail(order);
            await _db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return new PaymentCallbackResult(true, "order", order.OrderNumber, "tr");
        }
        else
        {
            payment.Status = PaymentStatus.Failed;
            payment.FailureReason = retrieve.ErrorMessage ?? "Ödeme doğrulama başarısız (tutar/durum uyuşmazlığı).";

            if (order.Status == OrderStatus.PendingPayment)
            {
                order.Status = OrderStatus.PaymentFailed;
                _db.OrderStatusHistories.Add(new OrderStatusHistory
                {
                    OrderId = order.Id,
                    FromStatus = OrderStatus.PendingPayment,
                    ToStatus = OrderStatus.PaymentFailed,
                    Note = payment.FailureReason
                });
            }

            EnqueuePaymentFailedEmail(order);
            await _db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return new PaymentCallbackResult(false, "order", order.OrderNumber, "tr");
        }
    }

    private async Task<PaymentCallbackResult> HandleBookingCallbackAsync(
        Payment payment,
        string token,
        string? remoteIp,
        CancellationToken ct)
    {
        var booking = await _db.Bookings
            .Include(b => b.Session)
                .ThenInclude(s => s.Location)
            .Include(b => b.Session)
                .ThenInclude(s => s.Service)
                    .ThenInclude(srv => srv.Translations)
            .FirstOrDefaultAsync(b => b.Id == payment.BookingId, ct)
            ?? throw new KeyNotFoundException("Randevu bulunamadı.");

        if (payment.Status == PaymentStatus.Paid)
        {
            return new PaymentCallbackResult(true, "booking", booking.ReferenceCode, "tr");
        }

        var retrieve = await _gateway.RetrieveCheckoutFormAsync(token, payment.ConversationId, ct);

        _db.PaymentEvents.Add(new PaymentEvent
        {
            PaymentId = payment.Id,
            EventType = "RetrieveCheckoutForm",
            RawPayload = retrieve.RawResponse,
            RemoteIp = remoteIp,
            ProcessedAt = DateTimeOffset.UtcNow
        });

        var isValidPayment =
            retrieve.Succeeded &&
            string.Equals(retrieve.PaymentStatus, "SUCCESS", StringComparison.OrdinalIgnoreCase) &&
            string.Equals(retrieve.ConversationId, payment.ConversationId, StringComparison.Ordinal) &&
            string.Equals(retrieve.Currency, booking.Currency, StringComparison.OrdinalIgnoreCase) &&
            retrieve.PaidPrice == payment.Amount;

        await using var tx = await _db.Database.BeginTransactionAsync(ct);

        if (isValidPayment)
        {
            var now = DateTimeOffset.UtcNow;
            var claimed = await _db.Payments
                .Where(p => p.Id == payment.Id && p.Status != PaymentStatus.Paid)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(p => p.Status, PaymentStatus.Paid)
                    .SetProperty(p => p.IyzicoPaymentId, retrieve.IyzicoPaymentId)
                    .SetProperty(p => p.PaidAt, now), ct);

            if (claimed == 0)
            {
                await tx.RollbackAsync(ct);
                return new PaymentCallbackResult(true, "booking", booking.ReferenceCode, "tr");
            }

            booking.PaymentId = payment.Id;
            booking.Status = BookingStatus.Confirmed;
            booking.ExpiresAt = null;
            if (booking.PaymentModeSnapshot == BookingPaymentMode.Deposit)
            {
                booking.DepositPaid = true;
            }

            EnqueueBookingConfirmedEmail(booking);
            await _db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return new PaymentCallbackResult(true, "booking", booking.ReferenceCode, "tr");
        }
        else
        {
            payment.Status = PaymentStatus.Failed;
            payment.FailureReason = retrieve.ErrorMessage ?? "Randevu ödeme doğrulaması başarısız.";

            _db.EmailOutboxes.Add(new EmailOutbox
            {
                ToAddress = booking.ContactEmail,
                Subject = $"Randevu Ödemesi Tamamlanamadı ({booking.ReferenceCode}) — Toprak & Sır",
                HtmlBody = $"<h2>Ödeme Tamamlanamadı — {WebUtility.HtmlEncode(booking.ReferenceCode)}</h2><p>Merhaba {WebUtility.HtmlEncode(booking.ContactName)}, randevu ödemeniz doğrulanamadı. Süre dolmadan tekrar deneyebilirsiniz.</p>",
                PlainTextBody = $"Randevu ödemesi başarısız: {booking.ReferenceCode}",
                Locale = "tr",
                Status = OutboxStatus.Pending
            });

            await _db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return new PaymentCallbackResult(false, "booking", booking.ReferenceCode, "tr");
        }
    }

    public async Task ReconcilePendingPaymentsAsync(CancellationToken ct = default)
    {
        var cutoff = DateTimeOffset.UtcNow.AddMinutes(-10);
        var pendingTokens = await _db.Payments
            .AsNoTracking()
            .Where(p => p.Status == PaymentStatus.Pending &&
                        p.IyzicoToken != null &&
                        p.CreatedAt <= cutoff)
            .Select(p => p.IyzicoToken!)
            .Take(20)
            .ToListAsync(ct);

        foreach (var token in pendingTokens)
        {
            try
            {
                await HandleIyzicoCallbackAsync(token, "reconciliation-worker", ct);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Pending ödeme mutabakatı sırasında hata oluştu.");
            }
        }
    }

    private void EnqueueBookingConfirmedEmail(Booking booking)
    {
        var serviceName = booking.Session.Service.Translations.FirstOrDefault(t => t.Locale == "tr")?.Name
            ?? booking.Session.Service.Translations.FirstOrDefault()?.Name
            ?? "Atölye";
        var istStart = TimeZoneInfo.ConvertTime(booking.Session.StartsAt, IstanbulTz);
        var locationText = booking.Session.Location is null
            ? "Toprak & Sır Seramik Atölyesi"
            : $"{booking.Session.Location.Name} — {booking.Session.Location.Address}, {booking.Session.Location.City}";

        var ics = IcsCalendarHelper.BuildEvent(
            booking.ReferenceCode,
            $"{serviceName} ({booking.ReferenceCode})",
            $"Kişi sayısı: {booking.PartySize}",
            locationText,
            booking.Session.StartsAt,
            booking.Session.EndsAt);

        _db.EmailOutboxes.Add(new EmailOutbox
        {
            ToAddress = booking.ContactEmail,
            Subject = $"Randevunuz Onaylandı ({booking.ReferenceCode}) — Toprak & Sır",
            HtmlBody = $"""
                <h2>Randevunuz Onaylandı — {WebUtility.HtmlEncode(booking.ReferenceCode)}</h2>
                <p>Merhaba {WebUtility.HtmlEncode(booking.ContactName)},</p>
                <p><strong>{WebUtility.HtmlEncode(serviceName)}</strong> randevunuz için ödemeniz alındı ve rezervasyonunuz kesinleşti.</p>
                <p><strong>Tarih / Saat:</strong> {istStart:dd.MM.yyyy HH:mm} (Europe/Istanbul)</p>
                <p><strong>Kişi Sayısı:</strong> {booking.PartySize}</p>
                """,
            PlainTextBody = $"Randevunuz onaylandı: {booking.ReferenceCode} | {serviceName} | {istStart:dd.MM.yyyy HH:mm}",
            CalendarIcs = ics,
            Locale = "tr",
            Status = OutboxStatus.Pending
        });
    }

    private void EnqueueOrderConfirmedEmail(Order order)
    {
        var itemLines = string.Join("", order.Items.Select(i =>
            $"<li>{WebUtility.HtmlEncode(i.ProductNameSnapshot)} x {i.Quantity} — {i.TotalPrice:0.00} {i.Currency}</li>"));

        var html = $"""
            <h2>Siparişiniz Alındı — {WebUtility.HtmlEncode(order.OrderNumber)}</h2>
            <p>Merhaba {WebUtility.HtmlEncode(order.ShippingFirstName)},</p>
            <p>Siparişiniz onaylandı ve hazırlanmaya başlandı.</p>
            <ul>{itemLines}</ul>
            <p><strong>Toplam:</strong> {order.TotalAmount:0.00} {order.Currency}</p>
            <p><strong>Teslimat Adresi:</strong> {WebUtility.HtmlEncode(order.ShippingAddressLine1)}, {WebUtility.HtmlEncode(order.ShippingDistrict)} / {WebUtility.HtmlEncode(order.ShippingCity)}</p>
            """;

        _db.EmailOutboxes.Add(new EmailOutbox
        {
            ToAddress = order.ContactEmail,
            Subject = $"Siparişiniz Alındı ({order.OrderNumber}) — Toprak & Sır",
            HtmlBody = html,
            PlainTextBody = $"Siparişiniz alındı: {order.OrderNumber} | Toplam: {order.TotalAmount:0.00} {order.Currency}",
            Locale = "tr",
            Status = OutboxStatus.Pending
        });
    }

    private void EnqueuePaymentFailedEmail(Order order)
    {
        var html = $"""
            <h2>Ödeme İşlemi Tamamlanamadı — {WebUtility.HtmlEncode(order.OrderNumber)}</h2>
            <p>Merhaba {WebUtility.HtmlEncode(order.ShippingFirstName)},</p>
            <p>{WebUtility.HtmlEncode(order.OrderNumber)} numaralı siparişiniz için ödeme doğrulanamadı. Rezervasyon süreniz dolmadan tekrar ödeme deneyebilirsiniz.</p>
            """;

        _db.EmailOutboxes.Add(new EmailOutbox
        {
            ToAddress = order.ContactEmail,
            Subject = $"Ödeme Başarısız ({order.OrderNumber}) — Toprak & Sır",
            HtmlBody = html,
            PlainTextBody = $"Ödeme başarısız: {order.OrderNumber}",
            Locale = "tr",
            Status = OutboxStatus.Pending
        });
    }

    private async Task<int> GetPaymentWindowMinutesAsync(CancellationToken ct)
    {
        var val = await _db.SiteSettings.AsNoTracking()
            .Where(s => s.Key == "PaymentWindowMinutes")
            .Select(s => s.Value)
            .FirstOrDefaultAsync(ct);
        return int.TryParse(val, out var parsed) && parsed > 0 ? parsed : 30;
    }

    private static TimeZoneInfo ResolveIstanbulTimeZone()
    {
        try { return TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul"); }
        catch { return TimeZoneInfo.FindSystemTimeZoneById("Turkey Standard Time"); }
    }
}
