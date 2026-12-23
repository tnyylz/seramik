using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Seramik.Application.Modules.Catalog;

namespace Seramik.Api.Controllers.V1;

[ApiController]
[Route("api/v1")]
[AllowAnonymous]
public sealed class CatalogController : ControllerBase
{
    private readonly ICatalogService _catalogService;

    public CatalogController(ICatalogService catalogService)
    {
        _catalogService = catalogService;
    }

    [HttpGet("categories")]
    public async Task<ActionResult<IReadOnlyList<CategoryDto>>> GetCategories(
        [FromQuery] string locale = "tr",
        CancellationToken ct = default)
    {
        var items = await _catalogService.GetCategoriesAsync(locale, ct);
        return Ok(items);
    }

    [HttpGet("collections")]
    public async Task<ActionResult<IReadOnlyList<CollectionDto>>> GetCollections(
        [FromQuery] string locale = "tr",
        CancellationToken ct = default)
    {
        var items = await _catalogService.GetCollectionsAsync(locale, ct);
        return Ok(items);
    }

    [HttpGet("products")]
    public async Task<ActionResult<PagedResult<ProductListItemDto>>> GetProducts(
        [FromQuery] ProductQueryParameters query,
        CancellationToken ct = default)
    {
        var result = await _catalogService.GetProductsAsync(query, ct);
        return Ok(result);
    }

    [HttpGet("products/{slug}")]
    public async Task<ActionResult<ProductDetailDto>> GetProductBySlug(
        string slug,
        [FromQuery] string locale = "tr",
        CancellationToken ct = default)
    {
        var product = await _catalogService.GetProductBySlugAsync(slug, locale, ct);
        if (product is null)
        {
            return NotFound();
        }

        return Ok(product);
    }

    [HttpGet("products/{id:guid}/recommendations")]
    public async Task<ActionResult<ProductRecommendationsDto>> GetProductRecommendations(
        Guid id,
        [FromQuery] string locale = "tr",
        CancellationToken ct = default)
    {
        var result = await _catalogService.GetProductRecommendationsAsync(id, locale, ct);
        return Ok(result);
    }
}
