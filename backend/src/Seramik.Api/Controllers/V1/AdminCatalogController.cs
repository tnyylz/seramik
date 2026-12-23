using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Seramik.Application.Common.Interfaces;
using Seramik.Application.Modules.Catalog;
using Seramik.Domain.Modules.Catalog;

namespace Seramik.Api.Controllers.V1;

[ApiController]
[Route("api/v1/admin")]
[Authorize(Roles = "Admin,Staff")]
public sealed class AdminCatalogController : ControllerBase
{
    private readonly ICatalogService _catalogService;
    private readonly IAuditLogService _audit;

    public AdminCatalogController(ICatalogService catalogService, IAuditLogService audit)
    {
        _catalogService = catalogService;
        _audit = audit;
    }

    // --- Categories ---

    [HttpGet("categories")]
    public async Task<ActionResult<PagedResult<AdminCategoryDto>>> GetCategories(
        [FromQuery] string? search,
        [FromQuery] bool? isActive,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        return Ok(await _catalogService.GetAdminCategoriesAsync(search, isActive, page, pageSize, ct));
    }

    [HttpGet("categories/{id:guid}")]
    public async Task<ActionResult<AdminCategoryDto>> GetCategory(Guid id, CancellationToken ct)
    {
        var category = await _catalogService.GetAdminCategoryByIdAsync(id, ct);
        return category is null ? NotFound() : Ok(category);
    }

    [HttpPost("categories")]
    public async Task<ActionResult<object>> CreateCategory(
        [FromBody] UpsertCategoryRequest request,
        CancellationToken ct)
    {
        var id = await _catalogService.CreateCategoryAsync(request, ct);
        await _audit.LogAsync("Create", "Category", id.ToString(), null, request, ct);
        return Created($"/api/v1/categories/{id}", new { id });
    }

    [HttpPut("categories/{id:guid}")]
    public async Task<IActionResult> UpdateCategory(
        Guid id,
        [FromBody] UpsertCategoryRequest request,
        CancellationToken ct)
    {
        var before = await _catalogService.GetAdminCategoryByIdAsync(id, ct);
        await _catalogService.UpdateCategoryAsync(id, request, ct);
        await _audit.LogAsync("Update", "Category", id.ToString(), before, request, ct);
        return NoContent();
    }

    [HttpDelete("categories/{id:guid}")]
    public async Task<IActionResult> DeleteCategory(Guid id, CancellationToken ct)
    {
        var before = await _catalogService.GetAdminCategoryByIdAsync(id, ct);
        await _catalogService.DeleteCategoryAsync(id, ct);
        await _audit.LogAsync("Delete", "Category", id.ToString(), before, new { isDeleted = true }, ct);
        return NoContent();
    }

    // --- Collections ---

    [HttpGet("collections")]
    public async Task<ActionResult<PagedResult<AdminCollectionDto>>> GetCollections(
        [FromQuery] string? search,
        [FromQuery] bool? isActive,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        return Ok(await _catalogService.GetAdminCollectionsAsync(search, isActive, page, pageSize, ct));
    }

    [HttpGet("collections/{id:guid}")]
    public async Task<ActionResult<AdminCollectionDto>> GetCollection(Guid id, CancellationToken ct)
    {
        var col = await _catalogService.GetAdminCollectionByIdAsync(id, ct);
        return col is null ? NotFound() : Ok(col);
    }

    [HttpPost("collections")]
    public async Task<ActionResult<object>> CreateCollection(
        [FromBody] UpsertCollectionRequest request,
        CancellationToken ct)
    {
        var id = await _catalogService.CreateCollectionAsync(request, ct);
        await _audit.LogAsync("Create", "Collection", id.ToString(), null, request, ct);
        return Created($"/api/v1/collections/{id}", new { id });
    }

    [HttpPut("collections/{id:guid}")]
    public async Task<IActionResult> UpdateCollection(
        Guid id,
        [FromBody] UpsertCollectionRequest request,
        CancellationToken ct)
    {
        var before = await _catalogService.GetAdminCollectionByIdAsync(id, ct);
        await _catalogService.UpdateCollectionAsync(id, request, ct);
        await _audit.LogAsync("Update", "Collection", id.ToString(), before, request, ct);
        return NoContent();
    }

    [HttpDelete("collections/{id:guid}")]
    public async Task<IActionResult> DeleteCollection(Guid id, CancellationToken ct)
    {
        var before = await _catalogService.GetAdminCollectionByIdAsync(id, ct);
        await _catalogService.DeleteCollectionAsync(id, ct);
        await _audit.LogAsync("Delete", "Collection", id.ToString(), before, new { isDeleted = true }, ct);
        return NoContent();
    }

    // --- Tags ---

    [HttpGet("tags")]
    public async Task<ActionResult<IReadOnlyList<TagDto>>> GetTags(CancellationToken ct)
    {
        return Ok(await _catalogService.GetTagsAsync(ct));
    }

    // --- Products ---

    [HttpGet("products")]
    public async Task<ActionResult<PagedResult<AdminProductListItemDto>>> GetProducts(
        [FromQuery] string? search,
        [FromQuery] Guid? categoryId,
        [FromQuery] ProductType? productType,
        [FromQuery] bool? isActive,
        [FromQuery] string? sortBy = "sort_order",
        [FromQuery] string? sortDir = "asc",
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        var query = new AdminProductQueryParameters(search, categoryId, productType, isActive, sortBy, sortDir, page, pageSize);
        return Ok(await _catalogService.GetAdminProductsAsync(query, ct));
    }

    [HttpGet("products/{id:guid}")]
    public async Task<ActionResult<AdminProductDetailDto>> GetProduct(Guid id, CancellationToken ct)
    {
        var product = await _catalogService.GetAdminProductByIdAsync(id, ct);
        return product is null ? NotFound() : Ok(product);
    }

    [HttpPost("products")]
    public async Task<ActionResult<object>> CreateProduct(
        [FromBody] UpsertProductRequest request,
        CancellationToken ct)
    {
        var id = await _catalogService.CreateProductAsync(request, ct);
        await _audit.LogAsync("Create", "Product", id.ToString(), null, request, ct);
        return Created($"/api/v1/products/{id}", new { id });
    }

    [HttpPut("products/{id:guid}")]
    public async Task<IActionResult> UpdateProduct(
        Guid id,
        [FromBody] UpsertProductRequest request,
        CancellationToken ct)
    {
        var before = await _catalogService.GetAdminProductByIdAsync(id, ct);
        await _catalogService.UpdateProductAsync(id, request, ct);
        await _audit.LogAsync("Update", "Product", id.ToString(), before, request, ct);
        return NoContent();
    }

    [HttpDelete("products/{id:guid}")]
    public async Task<IActionResult> DeleteProduct(Guid id, CancellationToken ct)
    {
        var before = await _catalogService.GetAdminProductByIdAsync(id, ct);
        await _catalogService.DeleteProductAsync(id, ct);
        await _audit.LogAsync("Delete", "Product", id.ToString(), before, new { isDeleted = true }, ct);
        return NoContent();
    }

    // --- Variants ---

    [HttpPost("products/{productId:guid}/variants")]
    public async Task<ActionResult<object>> CreateVariant(
        Guid productId,
        [FromBody] UpsertVariantRequest request,
        CancellationToken ct)
    {
        var id = await _catalogService.CreateVariantAsync(productId, request, ct);
        await _audit.LogAsync("Create", "ProductVariant", id.ToString(), null, new { productId, request }, ct);
        return Created($"/api/v1/products/{productId}/variants/{id}", new { id });
    }

    [HttpPut("products/{productId:guid}/variants/{variantId:guid}")]
    public async Task<IActionResult> UpdateVariant(
        Guid productId,
        Guid variantId,
        [FromBody] UpsertVariantRequest request,
        CancellationToken ct)
    {
        await _catalogService.UpdateVariantAsync(productId, variantId, request, ct);
        await _audit.LogAsync("Update", "ProductVariant", variantId.ToString(), null, new { productId, request }, ct);
        return NoContent();
    }

    [HttpDelete("products/{productId:guid}/variants/{variantId:guid}")]
    public async Task<IActionResult> DeleteVariant(
        Guid productId,
        Guid variantId,
        CancellationToken ct)
    {
        await _catalogService.DeleteVariantAsync(productId, variantId, ct);
        await _audit.LogAsync("Delete", "ProductVariant", variantId.ToString(), new { productId, variantId }, new { deleted = true }, ct);
        return NoContent();
    }

    // --- Product Images ---

    [HttpPost("products/{productId:guid}/images")]
    [RequestSizeLimit(10 * 1024 * 1024)]
    public async Task<ActionResult<ProductImageDto>> UploadProductImage(
        Guid productId,
        IFormFile file,
        [FromForm] string? altTextTr,
        [FromForm] string? altTextEn,
        [FromForm] int sortOrder = 0,
        [FromForm] bool isPrimary = false,
        [FromForm] Guid? productVariantId = null,
        CancellationToken ct = default)
    {
        if (file is null || file.Length == 0)
        {
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Geçersiz dosya",
                Detail = "Görsel dosyası boş olamaz."
            });
        }

        await using var stream = file.OpenReadStream();
        var image = await _catalogService.AddProductImageAsync(
            productId,
            stream,
            file.FileName,
            altTextTr,
            altTextEn,
            sortOrder,
            isPrimary,
            productVariantId,
            ct);

        await _audit.LogAsync("Create", "ProductImage", image.Id.ToString(), null, new { productId, image.StorageKey, isPrimary, sortOrder }, ct);
        return Ok(image);
    }

    [HttpPut("products/{productId:guid}/images/{imageId:guid}")]
    public async Task<ActionResult<AdminProductImageDto>> UpdateProductImage(
        Guid productId,
        Guid imageId,
        [FromBody] UpdateProductImageRequest request,
        CancellationToken ct)
    {
        var updated = await _catalogService.UpdateProductImageAsync(productId, imageId, request, ct);
        await _audit.LogAsync("Update", "ProductImage", imageId.ToString(), null, new { productId, request }, ct);
        return Ok(updated);
    }

    [HttpPut("products/{productId:guid}/images/reorder")]
    public async Task<IActionResult> ReorderProductImages(
        Guid productId,
        [FromBody] ReorderProductImagesRequest request,
        CancellationToken ct)
    {
        await _catalogService.ReorderProductImagesAsync(productId, request.ImageIds, ct);
        await _audit.LogAsync("Reorder", "ProductImage", productId.ToString(), null, request, ct);
        return NoContent();
    }

    [HttpDelete("products/{productId:guid}/images/{imageId:guid}")]
    public async Task<IActionResult> DeleteProductImage(
        Guid productId,
        Guid imageId,
        CancellationToken ct)
    {
        await _catalogService.DeleteProductImageAsync(productId, imageId, ct);
        await _audit.LogAsync("Delete", "ProductImage", imageId.ToString(), new { productId, imageId }, new { deleted = true }, ct);
        return NoContent();
    }

    // --- Stock ---

    [HttpGet("stock")]
    public async Task<ActionResult<PagedResult<AdminStockItemDto>>> GetStock(
        [FromQuery] string? search,
        [FromQuery] bool lowStockOnly = false,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        return Ok(await _catalogService.GetAdminStockAsync(search, lowStockOnly, page, pageSize, ct));
    }

    [HttpGet("stock/movements")]
    public async Task<ActionResult<PagedResult<StockMovementDto>>> GetStockMovements(
        [FromQuery] Guid? productId,
        [FromQuery] Guid? productVariantId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        return Ok(await _catalogService.GetStockMovementsAsync(productId, productVariantId, page, pageSize, ct));
    }

    [HttpPut("stock")]
    public async Task<IActionResult> AdjustStock(
        [FromBody] AdjustStockRequest request,
        CancellationToken ct)
    {
        var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        Guid? actorId = Guid.TryParse(userIdStr, out var parsed) ? parsed : null;

        await _catalogService.AdjustStockAsync(request, actorId, ct);
        await _audit.LogAsync("AdjustStock", "StockItem", request.ProductVariantId?.ToString() ?? request.ProductId.ToString(), null, request, ct);
        return NoContent();
    }
}
