using Microsoft.EntityFrameworkCore;
using Seramik.Application.Common.Interfaces;
using Seramik.Application.Modules.Admin;
using Seramik.Application.Modules.Catalog;
using Seramik.Application.Modules.Payments;
using Seramik.Domain.Modules.Notifications;
using Seramik.Domain.Modules.Orders;
using Seramik.Domain.Modules.Payments;

namespace Seramik.Infrastructure.Modules.Admin;

public sealed class AdminPaymentService : IAdminPaymentService
{
    private readonly IAppDbContext _db;
    private readonly IPaymentGateway _paymentGateway;

    public AdminPaymentService(IAppDbContext db, IPaymentGateway paymentGateway)
    {
        _db = db;
        _paymentGateway = paymentGateway;
    }

    public async Task<PagedResult<AdminPaymentListItemDto>> GetPaymentsAsync(
        PaymentStatus? status,
        string? search,
        int page = 1,
        int pageSize = 20,
        CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var q = _db.Payments.AsNoTracking().AsQueryable();
        if (status.HasValue) q = q.Where(p => p.Status == status.Value);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            q = q.Where(p =>
                p.ConversationId.ToLower().Contains(term) ||
                (p.IyzicoPaymentId != null && p.IyzicoPaymentId.ToLower().Contains(term)));
        }

        var total = await q.CountAsync(ct);
        var payments = await q
            .OrderByDescending(p => p.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        var orderIds = payments.Where(p => p.OrderId.HasValue).Select(p => p.OrderId!.Value).Distinct().ToList();
        var bookingIds = payments.Where(p => p.BookingId.HasValue).Select(p => p.BookingId!.Value).Distinct().ToList();

        var orderMap = orderIds.Count > 0
            ? await _db.Orders.AsNoTracking().Where(o => orderIds.Contains(o.Id)).ToDictionaryAsync(o => o.Id, o => o.OrderNumber, ct)
            : new Dictionary<Guid, string>();

        var bookingMap = bookingIds.Count > 0
            ? await _db.Bookings.AsNoTracking().Where(b => bookingIds.Contains(b.Id)).ToDictionaryAsync(b => b.Id, b => b.ReferenceCode, ct)
            : new Dictionary<Guid, string>();

        var items = payments.Select(p => new AdminPaymentListItemDto(
            p.Id,
            p.OrderId,
            p.OrderId.HasValue ? orderMap.GetValueOrDefault(p.OrderId.Value) : null,
            p.BookingId,
            p.BookingId.HasValue ? bookingMap.GetValueOrDefault(p.BookingId.Value) : null,
            p.Amount,
            p.Currency,
            p.Status,
            p.Provider,
            p.IyzicoPaymentId,
            p.ConversationId,
            p.FailureReason,
            p.PaidAt,
            p.CreatedAt)).ToList();

        return new PagedResult<AdminPaymentListItemDto>(items, total, page, pageSize);
    }

    public async Task<IReadOnlyList<AdminPaymentEventDto>> GetPaymentEventsAsync(Guid paymentId, CancellationToken ct = default)
    {
        return await _db.PaymentEvents.AsNoTracking()
            .Where(e => e.PaymentId == paymentId)
            .OrderByDescending(e => e.ReceivedAt)
            .Select(e => new AdminPaymentEventDto(
                e.Id,
                e.EventType,
                e.RawPayload,
                e.RemoteIp,
                e.ReceivedAt,
                e.ProcessedAt))
            .ToListAsync(ct);
    }

    public async Task<PagedResult<AdminRefundListItemDto>> GetRefundsAsync(
        RefundStatus? status,
        int page = 1,
        int pageSize = 20,
        CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var q = _db.PaymentRefunds.AsNoTracking().Include(r => r.Payment).AsQueryable();
        if (status.HasValue) q = q.Where(r => r.Status == status.Value);

        var total = await q.CountAsync(ct);
        var refunds = await q
            .OrderByDescending(r => r.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        var orderIds = refunds.Where(r => r.Payment.OrderId.HasValue).Select(r => r.Payment.OrderId!.Value).Distinct().ToList();
        var bookingIds = refunds.Where(r => r.Payment.BookingId.HasValue).Select(r => r.Payment.BookingId!.Value).Distinct().ToList();

        var orderMap = orderIds.Count > 0
            ? await _db.Orders.AsNoTracking().Where(o => orderIds.Contains(o.Id))
                .ToDictionaryAsync(o => o.Id, o => new { o.OrderNumber, o.ContactEmail }, ct)
            : [];

        var bookingMap = bookingIds.Count > 0
            ? await _db.Bookings.AsNoTracking().Where(b => bookingIds.Contains(b.Id))
                .ToDictionaryAsync(b => b.Id, b => new { b.ReferenceCode, b.ContactEmail }, ct)
            : [];

        var items = refunds.Select(r =>
        {
            var isOrder = r.Payment.OrderId.HasValue;
            var ord = isOrder ? orderMap.GetValueOrDefault(r.Payment.OrderId!.Value) : null;
            var bkg = !isOrder && r.Payment.BookingId.HasValue ? bookingMap.GetValueOrDefault(r.Payment.BookingId.Value) : null;

            return new AdminRefundListItemDto(
                r.Id,
                r.PaymentId,
                r.Payment.Amount,
                r.Amount,
                r.Payment.Currency,
                r.Status,
                r.IyzicoRefundReference,
                r.Reason,
                isOrder ? "Sipariş" : "Randevu",
                isOrder ? ord?.OrderNumber : bkg?.ReferenceCode,
                isOrder ? ord?.ContactEmail : bkg?.ContactEmail,
                r.CreatedAt);
        }).ToList();

        return new PagedResult<AdminRefundListItemDto>(items, total, page, pageSize);
    }

    public async Task<AdminRefundActionResultDto> ApproveRefundAsync(
        Guid refundId,
        Guid actorId,
        string? remoteIp,
        CancellationToken ct = default)
    {
        var refund = await _db.PaymentRefunds
            .Include(r => r.Payment)
            .FirstOrDefaultAsync(r => r.Id == refundId, ct)
            ?? throw new KeyNotFoundException("İade kaydı bulunamadı.");

        var payment = refund.Payment;

        // Çift tıklamaya karşı idempotent: zaten onaylanmışsa mevcut sonucu dön
        if (refund.Status == RefundStatus.Success)
        {
            return new AdminRefundActionResultDto(
                refund.Id,
                payment.Id,
                refund.Status,
                payment.Status,
                refund.Amount,
                refund.IyzicoRefundReference);
        }

        if (refund.Status != RefundStatus.Requested && refund.Status != RefundStatus.Pending)
        {
            throw new InvalidOperationException($"Bu iade kaydı onaylanabilir durumda değil ({refund.Status}).");
        }

        var alreadyRefunded = await _db.PaymentRefunds.AsNoTracking()
            .Where(r => r.PaymentId == payment.Id && r.Id != refund.Id && r.Status == RefundStatus.Success)
            .SumAsync(r => r.Amount, ct);

        if (alreadyRefunded + refund.Amount > payment.Amount)
        {
            throw new InvalidOperationException("Toplam iade tutarı ödeme tutarını aşamaz.");
        }

        var gatewayResult = await _paymentGateway.RefundAsync(
            new GatewayRefundRequest(
                payment.ConversationId,
                payment.IyzicoPaymentId ?? payment.ConversationId,
                refund.Amount,
                payment.Currency,
                remoteIp ?? "127.0.0.1",
                refund.Reason),
            ct);

        _db.PaymentEvents.Add(new PaymentEvent
        {
            PaymentId = payment.Id,
            EventType = gatewayResult.Succeeded ? "RefundSucceeded" : "RefundFailed",
            RawPayload = gatewayResult.RawResponse,
            RemoteIp = remoteIp,
            ProcessedAt = DateTimeOffset.UtcNow
        });

        if (!gatewayResult.Succeeded)
        {
            refund.Status = RefundStatus.Failed;
            await _db.SaveChangesAsync(ct);
            throw new InvalidOperationException(gatewayResult.ErrorMessage ?? "iyzico iade işlemi başarısız oldu.");
        }

        refund.Status = RefundStatus.Success;
        refund.IyzicoRefundReference = gatewayResult.RefundReference;

        var totalRefunded = alreadyRefunded + refund.Amount;
        payment.Status = totalRefunded >= payment.Amount
            ? PaymentStatus.Refunded
            : PaymentStatus.PartiallyRefunded;

        string? recipientEmail = null;
        string? refCode = null;

        if (payment.OrderId.HasValue)
        {
            var order = await _db.Orders.FirstOrDefaultAsync(o => o.Id == payment.OrderId.Value, ct);
            if (order is not null)
            {
                recipientEmail = order.ContactEmail;
                refCode = order.OrderNumber;
                if (payment.Status == PaymentStatus.Refunded && order.Status != OrderStatus.Refunded)
                {
                    var from = order.Status;
                    order.Status = OrderStatus.Refunded;
                    _db.OrderStatusHistories.Add(new OrderStatusHistory
                    {
                        OrderId = order.Id,
                        FromStatus = from,
                        ToStatus = OrderStatus.Refunded,
                        Note = $"İade tamamlandı ({refund.Amount:N2} {payment.Currency})",
                        ActorId = actorId
                    });
                }
            }
        }
        else if (payment.BookingId.HasValue)
        {
            var booking = await _db.Bookings.AsNoTracking().FirstOrDefaultAsync(b => b.Id == payment.BookingId.Value, ct);
            if (booking is not null)
            {
                recipientEmail = booking.ContactEmail;
                refCode = booking.ReferenceCode;
            }
        }

        if (!string.IsNullOrWhiteSpace(recipientEmail))
        {
            _db.EmailOutboxes.Add(new EmailOutbox
            {
                ToAddress = recipientEmail,
                Subject = $"İade İşleminiz Tamamlandı — {refCode ?? payment.ConversationId}",
                HtmlBody = $"<p>Merhaba,</p><p><strong>{refCode ?? payment.ConversationId}</strong> numaralı işleminiz için <strong>{refund.Amount:N2} {payment.Currency}</strong> tutarındaki iadeniz onaylanmıştır.</p><p>Toprak &amp; Sır</p>",
                PlainTextBody = $"{refund.Amount:N2} {payment.Currency} tutarındaki iadeniz onaylanmıştır."
            });
        }

        await _db.SaveChangesAsync(ct);

        return new AdminRefundActionResultDto(
            refund.Id,
            payment.Id,
            refund.Status,
            payment.Status,
            refund.Amount,
            refund.IyzicoRefundReference);
    }
}
