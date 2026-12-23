using Seramik.Domain.Common;

namespace Seramik.Domain.Modules.CustomOrders;

public enum CustomOrderStatus
{
    PendingReview,
    UnderReview,
    QuoteSent,
    QuoteApproved,
    QuoteRejected,
    Paid,
    InProduction,
    ReadyToShip,
    Shipped,
    Completed,
    Cancelled
}

public enum QuoteStatus
{
    Draft,
    Sent,
    Accepted,
    Rejected,
    Expired,
    Superseded
}

public class CustomOrderRequest : BaseEntity, IConcurrentEntity
{
    public string RequestNumber { get; set; } = string.Empty;
    public Guid? UserId { get; set; }
    public string? GuestEmail { get; set; }
    public string? GuestName { get; set; }
    public string? GuestPhone { get; set; }

    public string Description { get; set; } = string.Empty;
    public DateOnly? DesiredDate { get; set; }
    public decimal? BudgetMin { get; set; }
    public decimal? BudgetMax { get; set; }
    public string Currency { get; set; } = "TRY";
    public string? AdminNote { get; set; }
    public CustomOrderStatus Status { get; set; } = CustomOrderStatus.PendingReview;

    public Guid? LinkedOrderId { get; set; }

    public uint Version { get; set; } // xmin

    public ICollection<CustomOrderQuote> Quotes { get; set; } = new List<CustomOrderQuote>();
    public ICollection<CustomOrderAttachment> Attachments { get; set; } = new List<CustomOrderAttachment>();
    public ICollection<CustomOrderStatusHistory> StatusHistory { get; set; } = new List<CustomOrderStatusHistory>();
}

public class CustomOrderQuote : BaseEntity, IConcurrentEntity
{
    public Guid CustomOrderRequestId { get; set; }
    public CustomOrderRequest CustomOrderRequest { get; set; } = null!;

    public string QuoteNumber { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "TRY";
    public int EstimatedProductionDays { get; set; } = 14;
    public DateTimeOffset ValidUntil { get; set; }
    public string? Note { get; set; }
    public QuoteStatus Status { get; set; } = QuoteStatus.Draft;

    public uint Version { get; set; } // xmin
}

public class CustomOrderAttachment : BaseEntity
{
    public Guid CustomOrderRequestId { get; set; }
    public CustomOrderRequest CustomOrderRequest { get; set; } = null!;

    public string StorageKey { get; set; } = string.Empty;
    public string OriginalFileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long FileSizeBytes { get; set; }
}

public class CustomOrderStatusHistory : BaseEntity
{
    public Guid CustomOrderRequestId { get; set; }
    public CustomOrderRequest CustomOrderRequest { get; set; } = null!;

    public CustomOrderStatus FromStatus { get; set; }
    public CustomOrderStatus ToStatus { get; set; }
    public string? Note { get; set; }
    public Guid? ActorId { get; set; }
}
