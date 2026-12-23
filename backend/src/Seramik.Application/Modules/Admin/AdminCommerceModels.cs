using FluentValidation;
using Seramik.Application.Modules.Catalog;
using Seramik.Application.Modules.Orders;
using Seramik.Domain.Modules.Orders;
using Seramik.Domain.Modules.Payments;

namespace Seramik.Application.Modules.Admin;

// --- Admin Orders ---

public sealed record AdminOrderListItemDto(
    Guid Id,
    string OrderNumber,
    OrderStatus Status,
    string CustomerName,
    string ContactEmail,
    decimal TotalAmount,
    string Currency,
    int ItemCount,
    DateTimeOffset CreatedAt
);

public sealed record AdminOrderStatusHistoryDto(
    Guid Id,
    OrderStatus FromStatus,
    OrderStatus ToStatus,
    string? Note,
    Guid? ActorId,
    DateTimeOffset CreatedAt
);

public sealed record AdminShipmentDto(
    Guid Id,
    string CarrierName,
    string TrackingNumber,
    string? TrackingUrl,
    ShipmentStatus Status,
    DateTimeOffset? ShippedAt,
    DateTimeOffset? DeliveredAt
);

public sealed record AdminOrderDetailDto(
    Guid Id,
    string OrderNumber,
    OrderStatus Status,
    string ContactEmail,
    string ContactPhone,
    decimal Subtotal,
    decimal ShippingCost,
    decimal DiscountAmount,
    decimal GiftCardAmount,
    decimal TotalAmount,
    string Currency,
    bool IsGiftWrapped,
    string? GiftNote,
    AddressSnapshotInput ShippingAddress,
    AddressSnapshotInput BillingAddress,
    IReadOnlyList<OrderItemDto> Items,
    IReadOnlyList<AdminOrderStatusHistoryDto> StatusHistory,
    IReadOnlyList<AdminShipmentDto> Shipments,
    IReadOnlyList<AdminPaymentListItemDto> Payments,
    DateTimeOffset CreatedAt
);

public sealed record UpdateAdminOrderStatusRequest(
    OrderStatus NewStatus,
    string? Note
);

public sealed record UpsertShipmentRequest(
    string CarrierName,
    string TrackingNumber,
    string? TrackingUrl,
    bool MarkShipped = true
);

public sealed record AddOrderAdminNoteRequest(string Note);

public sealed class UpsertShipmentRequestValidator : AbstractValidator<UpsertShipmentRequest>
{
    public UpsertShipmentRequestValidator()
    {
        RuleFor(x => x.CarrierName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.TrackingNumber).NotEmpty().MaximumLength(120);
        RuleFor(x => x.TrackingUrl).MaximumLength(500);
    }
}

public sealed class AddOrderAdminNoteRequestValidator : AbstractValidator<AddOrderAdminNoteRequest>
{
    public AddOrderAdminNoteRequestValidator()
    {
        RuleFor(x => x.Note).NotEmpty().MaximumLength(1000);
    }
}

public interface IAdminOrderService
{
    Task<PagedResult<AdminOrderListItemDto>> GetOrdersAsync(
        OrderStatus? status,
        DateTimeOffset? from,
        DateTimeOffset? to,
        string? search,
        int page = 1,
        int pageSize = 20,
        CancellationToken ct = default);

    Task<AdminOrderDetailDto?> GetOrderByIdAsync(Guid id, CancellationToken ct = default);

    Task<AdminOrderDetailDto> ChangeStatusAsync(
        Guid id,
        UpdateAdminOrderStatusRequest request,
        Guid actorId,
        CancellationToken ct = default);

    Task<AdminOrderDetailDto> UpsertShipmentAsync(
        Guid id,
        UpsertShipmentRequest request,
        Guid actorId,
        CancellationToken ct = default);

    Task<AdminOrderDetailDto> AddNoteAsync(
        Guid id,
        string note,
        Guid actorId,
        CancellationToken ct = default);
}

// --- Admin Payments & Refunds ---

public sealed record AdminPaymentListItemDto(
    Guid Id,
    Guid? OrderId,
    string? OrderNumber,
    Guid? BookingId,
    string? BookingReferenceCode,
    decimal Amount,
    string Currency,
    PaymentStatus Status,
    string Provider,
    string? IyzicoPaymentId,
    string ConversationId,
    string? FailureReason,
    DateTimeOffset? PaidAt,
    DateTimeOffset CreatedAt
);

public sealed record AdminPaymentEventDto(
    Guid Id,
    string EventType,
    string RawPayload,
    string? RemoteIp,
    DateTimeOffset ReceivedAt,
    DateTimeOffset? ProcessedAt
);

public sealed record AdminRefundListItemDto(
    Guid Id,
    Guid PaymentId,
    decimal PaymentAmount,
    decimal RefundAmount,
    string Currency,
    RefundStatus Status,
    string? IyzicoRefundReference,
    string? Reason,
    string TargetType,
    string? ReferenceNumber,
    string? CustomerEmail,
    DateTimeOffset CreatedAt
);

public sealed record AdminRefundActionResultDto(
    Guid RefundId,
    Guid PaymentId,
    RefundStatus Status,
    PaymentStatus PaymentStatus,
    decimal Amount,
    string? IyzicoRefundReference
);

public interface IAdminPaymentService
{
    Task<PagedResult<AdminPaymentListItemDto>> GetPaymentsAsync(
        PaymentStatus? status,
        string? search,
        int page = 1,
        int pageSize = 20,
        CancellationToken ct = default);

    Task<IReadOnlyList<AdminPaymentEventDto>> GetPaymentEventsAsync(Guid paymentId, CancellationToken ct = default);

    Task<PagedResult<AdminRefundListItemDto>> GetRefundsAsync(
        RefundStatus? status,
        int page = 1,
        int pageSize = 20,
        CancellationToken ct = default);

    Task<AdminRefundActionResultDto> ApproveRefundAsync(
        Guid refundId,
        Guid actorId,
        string? remoteIp,
        CancellationToken ct = default);
}
