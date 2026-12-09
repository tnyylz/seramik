using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Seramik.Application.Modules.Catalog;

namespace Seramik.Api.Controllers.V1;

[ApiController]
[Route("api/v1/admin")]
[Authorize(Roles = "Admin,Staff")]
public sealed class AdminCatalogController : ControllerBase
{
    private readonly ICatalogService _catalogService;

    public AdminCatalogController(ICatalogService catalogService)
    {
        _catalogService = catalogService;
    }

    // --- Categories ---

    [HttpPost("categories")]
    public async Task<ActionResult<object>> CreateCategory(
        [FromBody] UpsertCategoryRequest request,
        CancellationToken ct)
    {
        var id = await _catalogService.CreateCategoryAsync(request, ct);
        return Created($"/api/v1/categories/{id}", new { id });
    }

    [HttpPut("categories/{id:guid}")]
    public async Task<IActionResult> UpdateCategory(
        Guid id,
        [FromBody] UpsertCategoryRequest request,
        CancellationToken ct)
    {
        await _catalogService.UpdateCategoryAsync(id, request, ct);
        return NoContent();
    }

    [HttpDelete("categories/{id:guid}")]
    public async Task<IActionResult> DeleteCategory(Guid id, CancellationToken ct)
    {
        await _catalogService.DeleteCategoryAsync(id, ct);
        return NoContent();
    }

    // --- Products ---

    [HttpPost("products")]
    public async Task<ActionResult<object>> CreateProduct(
        [FromBody] UpsertProductRequest request,
        CancellationToken ct)
    {
        var id = await _catalogService.CreateProductAsync(request, ct);
        return Created($"/api/v1/products/{id}", new { id });
    }

    [HttpPut("products/{id:guid}")]
    public async Task<IActionResult> UpdateProduct(
        Guid id,
        [FromBody] UpsertProductRequest request,
        CancellationToken ct)
    {
        await _catalogService.UpdateProductAsync(id, request, ct);
        return NoContent();
    }

    [HttpDelete("products/{id:guid}")]
    public async Task<IActionResult> DeleteProduct(Guid id, CancellationToken ct)
    {
        await _catalogService.DeleteProductAsync(id, ct);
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
        return NoContent();
    }

    [HttpDelete("products/{productId:guid}/variants/{variantId:guid}")]
    public async Task<IActionResult> DeleteVariant(
        Guid productId,
        Guid variantId,
        CancellationToken ct)
    {
        await _catalogService.DeleteVariantAsync(productId, variantId, ct);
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

        return Ok(image);
    }

    [HttpDelete("products/{productId:guid}/images/{imageId:guid}")]
    public async Task<IActionResult> DeleteProductImage(
        Guid productId,
        Guid imageId,
        CancellationToken ct)
    {
        await _catalogService.DeleteProductImageAsync(productId, imageId, ct);
        return NoContent();
    }

    // --- Stock ---

    [HttpPut("stock")]
    public async Task<IActionResult> AdjustStock(
        [FromBody] AdjustStockRequest request,
        CancellationToken ct)
    {
        var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        Guid? actorId = Guid.TryParse(userIdStr, out var parsed) ? parsed : null;

        await _catalogService.AdjustStockAsync(request, actorId, ct);
        return NoContent();
    }
}
