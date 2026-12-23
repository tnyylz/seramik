using Seramik.Domain.Common;

namespace Seramik.Domain.Modules.Payments;

public enum PaymentStatus
{
    Pending,
    Authorized,
    Paid,
    Failed,
    Refunded,
    PartiallyRefunded,
    Cancelled
}

public enum RefundStatus
{
    Requested,
    Pending,
    Success,
    Failed
}

public class Payment : BaseEntity, IConcurrentEntity
{
    public Guid? OrderId { get; set; }
    public Guid? BookingId { get; set; }

    public decimal Amount { get; set; }
    public string Currency { get; set; } = "TRY";
    public PaymentStatus Status { get; set; } = PaymentStatus.Pending;
    public string Provider { get; set; } = "iyzico";

    public string? IyzicoToken { get; set; }
    public string? IyzicoPaymentId { get; set; }
    public string ConversationId { get; set; } = string.Empty;
    public string? FailureReason { get; set; }
    public DateTimeOffset? PaidAt { get; set; }

    public uint Version { get; set; } // xmin

    public ICollection<PaymentEvent> Events { get; set; } = new List<PaymentEvent>();
    public ICollection<PaymentRefund> Refunds { get; set; } = new List<PaymentRefund>();
}

public class PaymentEvent : BaseEntity
{
    public Guid PaymentId { get; set; }
    public Payment Payment { get; set; } = null!;

    public string EventType { get; set; } = string.Empty;
    public string RawPayload { get; set; } = string.Empty;
    public string? RemoteIp { get; set; }
    public DateTimeOffset ReceivedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? ProcessedAt { get; set; }
}

public class PaymentRefund : BaseEntity
{
    public Guid PaymentId { get; set; }
    public Payment Payment { get; set; } = null!;

    public decimal Amount { get; set; }
    public RefundStatus Status { get; set; } = RefundStatus.Pending;
    public string? IyzicoRefundReference { get; set; } // UNIQUE
    public string? Reason { get; set; }
    public Guid? RequestedByUserId { get; set; }
}
