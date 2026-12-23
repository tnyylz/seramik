using Microsoft.EntityFrameworkCore;
using Seramik.Application.Common.Interfaces;
using Seramik.Application.Modules.Admin;
using Seramik.Application.Modules.Catalog;
using Seramik.Application.Modules.Orders;
using Seramik.Domain.Modules.Notifications;
using Seramik.Domain.Modules.Orders;

namespace Seramik.Infrastructure.Modules.Admin;

public sealed class AdminOrderService : IAdminOrderService
{
    private static readonly Dictionary<OrderStatus, OrderStatus[]> AllowedTransitions = new()
    {
        [OrderStatus.Processing] = [OrderStatus.InProduction, OrderStatus.Shipped, OrderStatus.Cancelled],
        [OrderStatus.InProduction] = [OrderStatus.Shipped, OrderStatus.Cancelled],
        [OrderStatus.Shipped] = [OrderStatus.Delivered],
    };

    private readonly IAppDbContext _db;

    public AdminOrderService(IAppDbContext db)
    {
        _db = db;
    }

    public async Task<PagedResult<AdminOrderListItemDto>> GetOrdersAsync(
        OrderStatus? status,
        DateTimeOffset? from,
        DateTimeOffset? to,
        string? search,
        int page = 1,
        int pageSize = 20,
        CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var q = _db.Orders.AsNoTracking().AsQueryable();

        if (status.HasValue) q = q.Where(o => o.Status == status.Value);
        if (from.HasValue) q = q.Where(o => o.CreatedAt >= from.Value);
        if (to.HasValue) q = q.Where(o => o.CreatedAt <= to.Value);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            q = q.Where(o =>
                o.OrderNumber.ToLower().Contains(term) ||
                o.ContactEmail.ToLower().Contains(term) ||
                (o.ShippingFirstName + " " + o.ShippingLastName).ToLower().Contains(term));
        }

        var total = await q.CountAsync(ct);
        var items = await q
            .OrderByDescending(o => o.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(o => new AdminOrderListItemDto(
                o.Id,
                o.OrderNumber,
                o.Status,
                o.ShippingFirstName + " " + o.ShippingLastName,
                o.ContactEmail,
                o.TotalAmount,
                o.Currency,
                o.Items.Count,
                o.CreatedAt))
            .ToListAsync(ct);

        return new PagedResult<AdminOrderListItemDto>(items, total, page, pageSize);
    }

    public async Task<AdminOrderDetailDto?> GetOrderByIdAsync(Guid id, CancellationToken ct = default)
    {
        var o = await _db.Orders.AsNoTracking()
            .Include(x => x.Items)
            .Include(x => x.StatusHistory)
            .Include(x => x.Shipments)
            .FirstOrDefaultAsync(x => x.Id == id, ct);

        if (o is null) return null;

        var payments = await _db.Payments.AsNoTracking()
            .Where(p => p.OrderId == o.Id)
            .OrderByDescending(p => p.CreatedAt)
            .Select(p => new AdminPaymentListItemDto(
                p.Id,
                p.OrderId,
                o.OrderNumber,
                p.BookingId,
                null,
                p.Amount,
                p.Currency,
                p.Status,
                p.Provider,
                p.IyzicoPaymentId,
                p.ConversationId,
                p.FailureReason,
                p.PaidAt,
                p.CreatedAt))
            .ToListAsync(ct);

        return new AdminOrderDetailDto(
            o.Id,
            o.OrderNumber,
            o.Status,
            o.ContactEmail,
            o.ContactPhone,
            o.Subtotal,
            o.ShippingCost,
            o.DiscountAmount,
            o.GiftCardAmount,
            o.TotalAmount,
            o.Currency,
            o.IsGiftWrapped,
            o.GiftNote,
            new AddressSnapshotInput(
                o.ShippingFirstName,
                o.ShippingLastName,
                o.ShippingPhone,
                o.ShippingAddressLine1,
                o.ShippingAddressLine2,
                o.ShippingCity,
                o.ShippingDistrict,
                o.ShippingPostalCode),
            new AddressSnapshotInput(
                o.BillingFirstName,
                o.BillingLastName,
                o.BillingPhone,
                o.BillingAddressLine1,
                o.BillingAddressLine2,
                o.BillingCity,
                o.BillingDistrict,
                o.BillingPostalCode),
            o.Items.Select(i => new OrderItemDto(
                i.Id,
                i.ProductNameSnapshot,
                i.VariantNameSnapshot,
                i.ImageUrlSnapshot,
                i.UnitPriceSnapshot,
                i.Quantity,
                i.TotalPrice,
                i.Currency)).ToList(),
            o.StatusHistory
                .OrderByDescending(h => h.CreatedAt)
                .Select(h => new AdminOrderStatusHistoryDto(h.Id, h.FromStatus, h.ToStatus, h.Note, h.ActorId, h.CreatedAt))
                .ToList(),
            o.Shipments
                .OrderByDescending(s => s.CreatedAt)
                .Select(s => new AdminShipmentDto(s.Id, s.CarrierName, s.TrackingNumber, s.TrackingUrl, s.Status, s.ShippedAt, s.DeliveredAt))
                .ToList(),
            payments,
            o.CreatedAt);
    }

    public async Task<AdminOrderDetailDto> ChangeStatusAsync(
        Guid id,
        UpdateAdminOrderStatusRequest request,
        Guid actorId,
        CancellationToken ct = default)
    {
        var order = await _db.Orders
            .Include(o => o.Shipments)
            .FirstOrDefaultAsync(o => o.Id == id, ct)
            ?? throw new KeyNotFoundException("Sipariş bulunamadı.");

        if (!AllowedTransitions.TryGetValue(order.Status, out var allowed) || !allowed.Contains(request.NewStatus))
        {
            throw new InvalidOperationException($"Geçersiz durum geçişi: {order.Status} → {request.NewStatus}.");
        }

        var from = order.Status;
        order.Status = request.NewStatus;

        _db.OrderStatusHistories.Add(new OrderStatusHistory
        {
            OrderId = order.Id,
            FromStatus = from,
            ToStatus = request.NewStatus,
            Note = request.Note,
            ActorId = actorId
        });

        if (request.NewStatus == OrderStatus.Shipped)
        {
            var latestShipment = order.Shipments.OrderByDescending(s => s.CreatedAt).FirstOrDefault();
            if (latestShipment is not null)
            {
                latestShipment.Status = ShipmentStatus.Shipped;
                latestShipment.ShippedAt ??= DateTimeOffset.UtcNow;
            }
            EnqueueShippedEmail(order, latestShipment);
        }
        else if (request.NewStatus == OrderStatus.Delivered)
        {
            var latestShipment = order.Shipments.OrderByDescending(s => s.CreatedAt).FirstOrDefault();
            if (latestShipment is not null)
            {
                latestShipment.Status = ShipmentStatus.Delivered;
                latestShipment.DeliveredAt ??= DateTimeOffset.UtcNow;
            }
        }

        await _db.SaveChangesAsync(ct);
        return (await GetOrderByIdAsync(id, ct))!;
    }

    public async Task<AdminOrderDetailDto> UpsertShipmentAsync(
        Guid id,
        UpsertShipmentRequest request,
        Guid actorId,
        CancellationToken ct = default)
    {
        var order = await _db.Orders
            .Include(o => o.Shipments)
            .FirstOrDefaultAsync(o => o.Id == id, ct)
            ?? throw new KeyNotFoundException("Sipariş bulunamadı.");

        var shipment = order.Shipments.OrderByDescending(s => s.CreatedAt).FirstOrDefault();
        if (shipment is null)
        {
            shipment = new Shipment
            {
                OrderId = order.Id,
                CarrierName = request.CarrierName.Trim(),
                TrackingNumber = request.TrackingNumber.Trim(),
                TrackingUrl = string.IsNullOrWhiteSpace(request.TrackingUrl) ? null : request.TrackingUrl.Trim(),
                Status = request.MarkShipped ? ShipmentStatus.Shipped : ShipmentStatus.Preparing,
                ShippedAt = request.MarkShipped ? DateTimeOffset.UtcNow : null
            };
            _db.Shipments.Add(shipment);
        }
        else
        {
            shipment.CarrierName = request.CarrierName.Trim();
            shipment.TrackingNumber = request.TrackingNumber.Trim();
            shipment.TrackingUrl = string.IsNullOrWhiteSpace(request.TrackingUrl) ? null : request.TrackingUrl.Trim();
            if (request.MarkShipped)
            {
                shipment.Status = ShipmentStatus.Shipped;
                shipment.ShippedAt ??= DateTimeOffset.UtcNow;
            }
        }

        if (request.MarkShipped &&
            AllowedTransitions.TryGetValue(order.Status, out var allowed) &&
            allowed.Contains(OrderStatus.Shipped))
        {
            var from = order.Status;
            order.Status = OrderStatus.Shipped;
            _db.OrderStatusHistories.Add(new OrderStatusHistory
            {
                OrderId = order.Id,
                FromStatus = from,
                ToStatus = OrderStatus.Shipped,
                Note = $"Kargoya verildi: {shipment.CarrierName} ({shipment.TrackingNumber})",
                ActorId = actorId
            });
            EnqueueShippedEmail(order, shipment);
        }

        await _db.SaveChangesAsync(ct);
        return (await GetOrderByIdAsync(id, ct))!;
    }

    public async Task<AdminOrderDetailDto> AddNoteAsync(
        Guid id,
        string note,
        Guid actorId,
        CancellationToken ct = default)
    {
        var order = await _db.Orders.FirstOrDefaultAsync(o => o.Id == id, ct)
            ?? throw new KeyNotFoundException("Sipariş bulunamadı.");

        _db.OrderStatusHistories.Add(new OrderStatusHistory
        {
            OrderId = order.Id,
            FromStatus = order.Status,
            ToStatus = order.Status,
            Note = note.Trim(),
            ActorId = actorId
        });

        await _db.SaveChangesAsync(ct);
        return (await GetOrderByIdAsync(id, ct))!;
    }

    private void EnqueueShippedEmail(Order order, Shipment? shipment)
    {
        if (string.IsNullOrWhiteSpace(order.ContactEmail)) return;
        var trackingInfo = shipment is not null
            ? $"<p>Kargo Firması: <strong>{shipment.CarrierName}</strong><br/>Takip Numarası: <strong>{shipment.TrackingNumber}</strong></p>"
            : string.Empty;

        _db.EmailOutboxes.Add(new EmailOutbox
        {
            ToAddress = order.ContactEmail,
            Subject = $"Siparişiniz Kargoya Verildi — {order.OrderNumber}",
            HtmlBody = $"<p>Merhaba {order.ShippingFirstName},</p><p><strong>{order.OrderNumber}</strong> numaralı siparişiniz kargoya verilmiştir.</p>{trackingInfo}<p>Toprak &amp; Sır</p>",
            PlainTextBody = $"Siparişiniz ({order.OrderNumber}) kargoya verilmiştir."
        });
    }
}
