using Seramik.Domain.Common;
using Seramik.Domain.Modules.Orders;

namespace Seramik.Domain.Modules.Reviews;

public enum ReviewStatus
{
    Pending,
    Approved,
    Rejected
}

public class Review : BaseEntity, ISoftDelete
{
    public Guid ProductId { get; set; }
    public Guid UserId { get; set; }

    // Doğrulanmış satın alma bağlantısı (FK)
    public Guid? OrderItemId { get; set; }
    public OrderItem? OrderItem { get; set; }

    public int Rating { get; set; } // 1-5
    public string? Title { get; set; }
    public string Body { get; set; } = string.Empty;

    // Yorum anındaki görünen ad; KVKK anonimleştirmede "Anonim"e çevrilir
    public string DisplayName { get; set; } = string.Empty;

    public ReviewStatus Status { get; set; } = ReviewStatus.Pending;

    // Onay / Ret denetim alanları
    public Guid? ApprovedByUserId { get; set; }
    public DateTimeOffset? ApprovedAt { get; set; }
    public string? RejectionReason { get; set; }

    public bool IsDeleted { get; set; }

    public ICollection<ReviewImage> Images { get; set; } = new List<ReviewImage>();
}

public class ReviewImage : BaseEntity
{
    public Guid ReviewId { get; set; }
    public Review Review { get; set; } = null!;

    public string StorageKey { get; set; } = string.Empty;
    public string? AltText { get; set; }
    public int SortOrder { get; set; }
}
