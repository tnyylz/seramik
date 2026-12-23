using Seramik.Domain.Common;

namespace Seramik.Domain.Modules.Notifications;

public enum OutboxStatus
{
    Pending,
    Sent,
    Failed,
    Cancelled
}

public class BackInStockSubscription : BaseEntity
{
    public Guid ProductId { get; set; }
    public Guid? ProductVariantId { get; set; }

    public Guid? UserId { get; set; }
    public string? GuestEmail { get; set; }

    public bool IsNotified { get; set; }
    public DateTimeOffset? NotifiedAt { get; set; }
}

public class EmailOutbox : BaseEntity
{
    public string ToAddress { get; set; } = string.Empty;
    public string Subject { get; set; } = string.Empty;
    public string HtmlBody { get; set; } = string.Empty;
    public string? PlainTextBody { get; set; }
    public string? CalendarIcs { get; set; }

    // ASP.NET Core Data Protection ile şifrelenmiş hassas içerik (örn. hediye çeki kodu); başarıyla gönderilince temizlenir
    public string? SensitivePayloadProtected { get; set; }

    public string Locale { get; set; } = "tr";

    public OutboxStatus Status { get; set; } = OutboxStatus.Pending;
    public int Attempts { get; set; }
    public DateTimeOffset? LastAttemptAt { get; set; }
    public DateTimeOffset? ScheduledAt { get; set; }
    public DateTimeOffset? SentAt { get; set; }
    public string? LastError { get; set; }
}
