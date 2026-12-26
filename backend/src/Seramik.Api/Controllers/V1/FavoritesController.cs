using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Seramik.Application.Common.Interfaces;
using Seramik.Application.Modules.Catalog;
using Seramik.Domain.Modules.Favorites;

namespace Seramik.Api.Controllers.V1;

[ApiController]
[Route("api/v1/favorites")]
[Authorize]
public sealed class FavoritesController : ControllerBase
{
    private readonly IAppDbContext _db;
    private readonly IImageStorage _imageStorage;

    public FavoritesController(IAppDbContext db, IImageStorage imageStorage)
    {
        _db = db;
        _imageStorage = imageStorage;
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ProductListItemDto>>> List([FromQuery] string locale = "tr", CancellationToken ct = default)
    {
        var userId = GetUserId();
        var loc = locale.Equals("en", StringComparison.OrdinalIgnoreCase) ? "en" : "tr";

        var favProductIds = await _db.Favorites.AsNoTracking()
            .Where(f => f.UserId == userId)
            .OrderByDescending(f => f.CreatedAt)
            .Select(f => f.ProductId)
            .ToListAsync(ct);

        if (favProductIds.Count == 0) return Ok(Array.Empty<ProductListItemDto>());

        var products = await _db.Products.AsNoTracking()
            .Where(p => favProductIds.Contains(p.Id) && p.IsActive)
            .Include(p => p.Translations)
            .Include(p => p.Category).ThenInclude(c => c.Translations)
            .Include(p => p.Images)
            .ToListAsync(ct);

        var stockMap = await _db.StockItems.AsNoTracking()
            .Where(s => s.ProductId.HasValue && favProductIds.Contains(s.ProductId.Value))
            .GroupBy(s => s.ProductId!.Value)
            .Select(g => new { ProductId = g.Key, Available = g.Sum(x => Math.Max(0, x.QuantityOnHand - x.QuantityReserved)) })
            .ToDictionaryAsync(x => x.ProductId, x => x.Available, ct);

        var result = products.Select(p =>
        {
            var tr = p.Translations.FirstOrDefault(t => t.Locale == loc) ?? p.Translations.FirstOrDefault(t => t.Locale == "tr") ?? p.Translations.FirstOrDefault();
            var catTr = p.Category.Translations.FirstOrDefault(t => t.Locale == loc) ?? p.Category.Translations.FirstOrDefault(t => t.Locale == "tr") ?? p.Category.Translations.FirstOrDefault();
            var img = p.Images.OrderByDescending(i => i.IsPrimary).ThenBy(i => i.SortOrder).FirstOrDefault();
            var imgDto = img is null ? null : new ProductImageDto(
                img.Id, img.StorageKey,
                _imageStorage.GetUrl(img.StorageKey, ImageSize.Small),
                _imageStorage.GetUrl(img.StorageKey, ImageSize.Medium),
                _imageStorage.GetUrl(img.StorageKey, ImageSize.Large),
                img.Width, img.Height,
                loc == "en" ? (img.AltTextEn ?? img.AltTextTr) : img.AltTextTr,
                img.SortOrder, img.IsPrimary, img.ProductVariantId);

            return new ProductListItemDto(
                p.Id,
                tr?.Name ?? "-",
                tr?.Slug ?? "-",
                p.ProductType,
                p.PreOrderEnabled,
                p.EstimatedProductionDays,
                p.BasePrice,
                p.Currency,
                stockMap.GetValueOrDefault(p.Id, 0),
                catTr?.Name ?? "-",
                catTr?.Slug ?? "-",
                imgDto);
        }).ToList();

        return Ok(result);
    }

    [HttpPost("{productId:guid}")]
    [EnableRateLimiting("commerce")]
    public async Task<IActionResult> Add(Guid productId, CancellationToken ct)
    {
        var userId = GetUserId();
        var exists = await _db.Favorites.AnyAsync(f => f.UserId == userId && f.ProductId == productId, ct);
        if (!exists)
        {
            if (!await _db.Products.AnyAsync(p => p.Id == productId && p.IsActive, ct))
                return NotFound();

            _db.Favorites.Add(new Favorite { UserId = userId, ProductId = productId });
            await _db.SaveChangesAsync(ct);
        }
        return NoContent();
    }

    [HttpDelete("{productId:guid}")]
    [EnableRateLimiting("commerce")]
    public async Task<IActionResult> Remove(Guid productId, CancellationToken ct)
    {
        var userId = GetUserId();
        var fav = await _db.Favorites.FirstOrDefaultAsync(f => f.UserId == userId && f.ProductId == productId, ct);
        if (fav is not null)
        {
            _db.Favorites.Remove(fav);
            await _db.SaveChangesAsync(ct);
        }
        return NoContent();
    }

    private Guid GetUserId()
    {
        var raw = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(raw, out var id) ? id : throw new UnauthorizedAccessException("Oturum geçersiz.");
    }
}
