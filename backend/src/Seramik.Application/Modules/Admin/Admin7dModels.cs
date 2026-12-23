using Seramik.Domain.Modules.Reviews;

namespace Seramik.Application.Modules.Admin;

// --- Reviews ---
public sealed record PublicReviewDto(
    Guid Id,
    int Rating,
    string? Title,
    string Body,
    string DisplayName,
    DateTimeOffset CreatedAt
);

public sealed record CreateReviewRequest(
    int Rating,
    string? Title,
    string Body
);

public sealed record AdminReviewDto(
    Guid Id,
    Guid ProductId,
    string ProductNameTr,
    Guid UserId,
    int Rating,
    string? Title,
    string Body,
    string DisplayName,
    ReviewStatus Status,
    string? RejectionReason,
    DateTimeOffset CreatedAt
);

public sealed record RejectReviewRequest(string? Reason);

// --- Content ---
public sealed record PageTranslationInput(
    string Locale,
    string Title,
    string Body,
    string? MetaTitle,
    string? MetaDescription
);

public sealed record UpsertPageRequest(
    string Slug,
    bool IsPublished,
    IReadOnlyList<PageTranslationInput> Translations
);

public sealed record AdminPageDto(
    Guid Id,
    string Slug,
    bool IsPublished,
    DateTimeOffset? PublishedAt,
    IReadOnlyList<PageTranslationInput> Translations
);

public sealed record PublicPageDto(
    string Slug,
    string Title,
    string BodyMarkdown,
    string RenderedHtml,
    string? MetaTitle,
    string? MetaDescription
);

public sealed record BlogPostTranslationInput(
    string Locale,
    string Title,
    string Slug,
    string? Excerpt,
    string Body,
    string? MetaTitle,
    string? MetaDescription
);

public sealed record UpsertBlogPostRequest(
    bool IsPublished,
    DateTimeOffset? PublishedAt,
    IReadOnlyList<BlogPostTranslationInput> Translations
);

public sealed record AdminBlogPostDto(
    Guid Id,
    string? CoverUrl,
    bool IsPublished,
    DateTimeOffset? PublishedAt,
    IReadOnlyList<BlogPostTranslationInput> Translations
);

public sealed record PublicBlogPostSummaryDto(
    Guid Id,
    string Title,
    string Slug,
    string? Excerpt,
    string? CoverUrl,
    DateTimeOffset? PublishedAt
);

public sealed record PublicBlogPostDetailDto(
    Guid Id,
    string Title,
    string Slug,
    string? Excerpt,
    string RenderedHtml,
    string? CoverUrl,
    string? MetaTitle,
    string? MetaDescription,
    DateTimeOffset? PublishedAt
);

public sealed record GalleryTranslationInput(
    string Locale,
    string Title,
    string? Caption
);

public sealed record AdminGalleryItemDto(
    Guid Id,
    string ImageUrl,
    int SortOrder,
    bool IsPublished,
    IReadOnlyList<GalleryTranslationInput> Translations
);

public sealed record PublicGalleryItemDto(
    Guid Id,
    string ImageUrl,
    string Title,
    string? Caption,
    int SortOrder
);

public sealed record UpdateGalleryItemRequest(
    int SortOrder,
    bool IsPublished,
    IReadOnlyList<GalleryTranslationInput> Translations
);

// --- Users ---
public sealed record AdminUserListItemDto(
    Guid Id,
    string Email,
    string FirstName,
    string LastName,
    IReadOnlyList<string> Roles,
    bool EmailConfirmed,
    bool TwoFactorEnabled,
    DateTimeOffset? LockoutEnd,
    bool IsDeleted,
    DateTimeOffset CreatedAt
);

public sealed record UpdateUserRolesRequest(IReadOnlyList<string> Roles);
public sealed record AnonymizeUserVerifiedRequest(string Password);

// --- Audit ---
public sealed record AdminAuditLogDto(
    Guid Id,
    Guid? ActorId,
    string? ActorEmail,
    string Action,
    string EntityType,
    string EntityId,
    string? OldValues,
    string? NewValues,
    string? IpAddress,
    DateTimeOffset CreatedAt
);

// --- Settings ---
public sealed record SiteSettingDto(
    string Key,
    string Value,
    string? Description
);

public sealed record UpdateSiteSettingsRequest(
    IReadOnlyList<SiteSettingItemInput> Settings
);

public sealed record SiteSettingItemInput(
    string Key,
    string Value,
    string? Description
);

// --- Reports ---
public sealed record TopProductReportDto(
    Guid? ProductId,
    string ProductName,
    int QuantitySold,
    decimal Revenue
);

public sealed record StatusBreakdownDto(
    string Status,
    int Count,
    decimal Amount
);

public sealed record SalesReportDto(
    DateTimeOffset From,
    DateTimeOffset To,
    int OrderCount,
    decimal TotalRevenue,
    IReadOnlyList<TopProductReportDto> TopProducts,
    IReadOnlyList<StatusBreakdownDto> PaymentStatusBreakdown,
    int TotalSessionCapacity,
    int TotalSessionBooked,
    decimal BookingOccupancyRate
);
