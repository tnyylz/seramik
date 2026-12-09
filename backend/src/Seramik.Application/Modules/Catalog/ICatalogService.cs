namespace Seramik.Application.Modules.Catalog;

public interface ICatalogService
{
    // Public
    Task<IReadOnlyList<CategoryDto>> GetCategoriesAsync(string locale = "tr", CancellationToken ct = default);
    Task<IReadOnlyList<CollectionDto>> GetCollectionsAsync(string locale = "tr", CancellationToken ct = default);
    Task<PagedResult<ProductListItemDto>> GetProductsAsync(ProductQueryParameters query, CancellationToken ct = default);
    Task<ProductDetailDto?> GetProductBySlugAsync(string slug, string locale = "tr", CancellationToken ct = default);

    // Admin
    Task<Guid> CreateCategoryAsync(UpsertCategoryRequest request, CancellationToken ct = default);
    Task UpdateCategoryAsync(Guid id, UpsertCategoryRequest request, CancellationToken ct = default);
    Task DeleteCategoryAsync(Guid id, CancellationToken ct = default);

    Task<Guid> CreateProductAsync(UpsertProductRequest request, CancellationToken ct = default);
    Task UpdateProductAsync(Guid id, UpsertProductRequest request, CancellationToken ct = default);
    Task DeleteProductAsync(Guid id, CancellationToken ct = default);

    Task<Guid> CreateVariantAsync(Guid productId, UpsertVariantRequest request, CancellationToken ct = default);
    Task UpdateVariantAsync(Guid productId, Guid variantId, UpsertVariantRequest request, CancellationToken ct = default);
    Task DeleteVariantAsync(Guid productId, Guid variantId, CancellationToken ct = default);

    Task<ProductImageDto> AddProductImageAsync(
        Guid productId,
        Stream fileStream,
        string originalFileName,
        string? altTextTr,
        string? altTextEn,
        int sortOrder,
        bool isPrimary,
        Guid? productVariantId,
        CancellationToken ct = default);

    Task DeleteProductImageAsync(Guid productId, Guid imageId, CancellationToken ct = default);
    Task AdjustStockAsync(AdjustStockRequest request, Guid? actorId, CancellationToken ct = default);
}
