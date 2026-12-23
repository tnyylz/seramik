namespace Seramik.Application.Modules.Catalog;

public interface ICatalogService
{
    // Public
    Task<IReadOnlyList<CategoryDto>> GetCategoriesAsync(string locale = "tr", CancellationToken ct = default);
    Task<IReadOnlyList<CollectionDto>> GetCollectionsAsync(string locale = "tr", CancellationToken ct = default);
    Task<PagedResult<ProductListItemDto>> GetProductsAsync(ProductQueryParameters query, CancellationToken ct = default);
    Task<ProductDetailDto?> GetProductBySlugAsync(string slug, string locale = "tr", CancellationToken ct = default);
    Task<ProductRecommendationsDto> GetProductRecommendationsAsync(Guid productId, string locale = "tr", CancellationToken ct = default);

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

    // Admin Queries & Extended CRUD
    Task<PagedResult<AdminProductListItemDto>> GetAdminProductsAsync(AdminProductQueryParameters query, CancellationToken ct = default);
    Task<AdminProductDetailDto?> GetAdminProductByIdAsync(Guid id, CancellationToken ct = default);
    Task<AdminProductImageDto> UpdateProductImageAsync(Guid productId, Guid imageId, UpdateProductImageRequest request, CancellationToken ct = default);
    Task ReorderProductImagesAsync(Guid productId, IReadOnlyList<Guid> imageIds, CancellationToken ct = default);

    Task<PagedResult<AdminCategoryDto>> GetAdminCategoriesAsync(string? search, bool? isActive, int page = 1, int pageSize = 20, CancellationToken ct = default);
    Task<AdminCategoryDto?> GetAdminCategoryByIdAsync(Guid id, CancellationToken ct = default);

    Task<PagedResult<AdminCollectionDto>> GetAdminCollectionsAsync(string? search, bool? isActive, int page = 1, int pageSize = 20, CancellationToken ct = default);
    Task<AdminCollectionDto?> GetAdminCollectionByIdAsync(Guid id, CancellationToken ct = default);
    Task<Guid> CreateCollectionAsync(UpsertCollectionRequest request, CancellationToken ct = default);
    Task UpdateCollectionAsync(Guid id, UpsertCollectionRequest request, CancellationToken ct = default);
    Task DeleteCollectionAsync(Guid id, CancellationToken ct = default);

    Task<IReadOnlyList<TagDto>> GetTagsAsync(CancellationToken ct = default);
    Task<PagedResult<AdminStockItemDto>> GetAdminStockAsync(string? search, bool lowStockOnly = false, int page = 1, int pageSize = 20, CancellationToken ct = default);
    Task<PagedResult<StockMovementDto>> GetStockMovementsAsync(Guid? productId, Guid? productVariantId, int page = 1, int pageSize = 20, CancellationToken ct = default);
}
