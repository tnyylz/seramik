using Seramik.Domain.Modules.Catalog;

namespace Seramik.Application.Modules.Catalog;

public sealed record PagedResult<T>(
    IReadOnlyList<T> Items,
    int TotalCount,
    int Page,
    int PageSize
)
{
    public int TotalPages => PageSize > 0 ? (int)Math.Ceiling((double)TotalCount / PageSize) : 0;
}

public sealed record CategoryDto(
    Guid Id,
    Guid? ParentCategoryId,
    string Name,
    string Slug,
    string? Description,
    string? MetaTitle,
    string? MetaDescription,
    string? ImageUrl,
    int SortOrder
);

public sealed record CollectionDto(
    Guid Id,
    string Slug,
    string Title,
    string? Description,
    string? ImageUrl,
    int SortOrder
);

public sealed record ProductImageDto(
    Guid Id,
    string StorageKey,
    string Url400,
    string Url800,
    string Url1600,
    int Width,
    int Height,
    string? AltText,
    int SortOrder,
    bool IsPrimary,
    Guid? ProductVariantId
);

public sealed record ProductVariantDto(
    Guid Id,
    string Sku,
    string OptionName,
    string OptionValue,
    decimal Price,
    string Currency,
    int AvailableStock,
    bool IsActive,
    int SortOrder
);

public sealed record ProductListItemDto(
    Guid Id,
    string Name,
    string Slug,
    ProductType ProductType,
    bool PreOrderEnabled,
    int? EstimatedProductionDays,
    decimal BasePrice,
    string Currency,
    int AvailableStock,
    string CategoryName,
    string CategorySlug,
    ProductImageDto? PrimaryImage
);

public sealed record ProductDetailDto(
    Guid Id,
    Guid CategoryId,
    string CategoryName,
    string CategorySlug,
    string Name,
    string Slug,
    string? Description,
    string? MetaTitle,
    string? MetaDescription,
    ProductType ProductType,
    bool PreOrderEnabled,
    int? EstimatedProductionDays,
    decimal BasePrice,
    string Currency,
    int AvailableStock,
    IReadOnlyList<ProductImageDto> Images,
    IReadOnlyList<ProductVariantDto> Variants,
    IReadOnlyList<string> Tags
);

public sealed record ProductQueryParameters(
    string Locale = "tr",
    string? CategorySlug = null,
    string? CollectionSlug = null,
    string? TagSlug = null,
    string? Sort = "sort_order",
    int Page = 1,
    int PageSize = 12
);

// --- Admin Write DTOs ---

public sealed record TranslationInputDto(
    string Locale,
    string Name,
    string Slug,
    string? Description,
    string? MetaTitle,
    string? MetaDescription
);

public sealed record UpsertCategoryRequest(
    Guid? ParentCategoryId,
    string? ImageStorageKey,
    int SortOrder,
    bool IsActive,
    IReadOnlyList<TranslationInputDto> Translations
);

public sealed record UpsertProductRequest(
    Guid CategoryId,
    ProductType ProductType,
    bool PreOrderEnabled,
    int? EstimatedProductionDays,
    decimal BasePrice,
    string Currency,
    int SortOrder,
    bool IsActive,
    int InitialStockOnHand,
    IReadOnlyList<TranslationInputDto> Translations,
    IReadOnlyList<Guid>? TagIds,
    IReadOnlyList<Guid>? CollectionIds
);

public sealed record UpsertVariantRequest(
    string Sku,
    string OptionName,
    string OptionValue,
    decimal Price,
    string Currency,
    bool IsActive,
    int SortOrder,
    int? InitialStockOnHand
);

public sealed record AdjustStockRequest(
    Guid ProductId,
    Guid? ProductVariantId,
    int QuantityDelta,
    string? Note
);
