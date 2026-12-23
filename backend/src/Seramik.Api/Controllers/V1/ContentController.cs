using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Seramik.Application.Common.Interfaces;
using Seramik.Application.Common.Security;
using Seramik.Application.Modules.Admin;
using Seramik.Application.Modules.Catalog;

namespace Seramik.Api.Controllers.V1;

[ApiController]
[Route("api/v1/content")]
[AllowAnonymous]
public sealed class ContentController : ControllerBase
{
    private readonly IAppDbContext _db;
    private readonly IImageStorage _imageStorage;

    public ContentController(IAppDbContext db, IImageStorage imageStorage)
    {
        _db = db;
        _imageStorage = imageStorage;
    }

    [HttpGet("pages/{slug}")]
    public async Task<ActionResult<PublicPageDto>> GetPage(string slug, [FromQuery] string locale = "tr", CancellationToken ct = default)
    {
        var loc = locale.Equals("en", StringComparison.OrdinalIgnoreCase) ? "en" : "tr";
        var normalized = slug.Trim().ToLowerInvariant();

        var page = await _db.Pages.AsNoTracking()
            .Include(p => p.Translations)
            .FirstOrDefaultAsync(p => p.Slug == normalized && p.IsPublished, ct);

        if (page is null) return NotFound();

        var tr = page.Translations.FirstOrDefault(t => t.Locale == loc)
              ?? page.Translations.FirstOrDefault(t => t.Locale == "tr")
              ?? page.Translations.FirstOrDefault();

        if (tr is null) return NotFound();

        return Ok(new PublicPageDto(
            page.Slug,
            tr.Title,
            tr.Body,
            MarkdownSanitizer.RenderSafeHtml(tr.Body),
            tr.MetaTitle,
            tr.MetaDescription));
    }

    [HttpGet("blog")]
    public async Task<ActionResult<PagedResult<PublicBlogPostSummaryDto>>> ListBlog(
        [FromQuery] string locale = "tr",
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 12,
        CancellationToken ct = default)
    {
        var loc = locale.Equals("en", StringComparison.OrdinalIgnoreCase) ? "en" : "tr";
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 50);

        var q = _db.BlogPosts.AsNoTracking()
            .Include(b => b.Translations)
            .Where(b => b.IsPublished)
            .OrderByDescending(b => b.PublishedAt ?? b.CreatedAt);

        var total = await q.CountAsync(ct);
        var posts = await q.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);

        var items = posts.Select(b =>
        {
            var tr = b.Translations.FirstOrDefault(t => t.Locale == loc)
                  ?? b.Translations.FirstOrDefault(t => t.Locale == "tr")
                  ?? b.Translations.FirstOrDefault();
            return new PublicBlogPostSummaryDto(
                b.Id,
                tr?.Title ?? "-",
                tr?.Slug ?? b.Id.ToString(),
                tr?.Excerpt,
                string.IsNullOrEmpty(b.FeaturedImageStorageKey) ? null : _imageStorage.GetUrl(b.FeaturedImageStorageKey, ImageSize.Medium),
                b.PublishedAt ?? b.CreatedAt);
        }).ToList();

        return Ok(new PagedResult<PublicBlogPostSummaryDto>(items, total, page, pageSize));
    }

    [HttpGet("blog/{slug}")]
    public async Task<ActionResult<PublicBlogPostDetailDto>> GetBlogPost(string slug, [FromQuery] string locale = "tr", CancellationToken ct = default)
    {
        var loc = locale.Equals("en", StringComparison.OrdinalIgnoreCase) ? "en" : "tr";
        var normalized = slug.Trim().ToLowerInvariant();

        var post = await _db.BlogPosts.AsNoTracking()
            .Include(b => b.Translations)
            .FirstOrDefaultAsync(b => b.IsPublished && b.Translations.Any(t => t.Slug == normalized), ct);

        if (post is null) return NotFound();

        var tr = post.Translations.FirstOrDefault(t => t.Locale == loc)
              ?? post.Translations.FirstOrDefault(t => t.Locale == "tr")
              ?? post.Translations.FirstOrDefault();

        if (tr is null) return NotFound();

        return Ok(new PublicBlogPostDetailDto(
            post.Id,
            tr.Title,
            tr.Slug,
            tr.Excerpt,
            MarkdownSanitizer.RenderSafeHtml(tr.Body),
            string.IsNullOrEmpty(post.FeaturedImageStorageKey) ? null : _imageStorage.GetUrl(post.FeaturedImageStorageKey, ImageSize.Large),
            tr.MetaTitle,
            tr.MetaDescription,
            post.PublishedAt ?? post.CreatedAt));
    }

    [HttpGet("gallery")]
    public async Task<ActionResult<IReadOnlyList<PublicGalleryItemDto>>> ListGallery([FromQuery] string locale = "tr", CancellationToken ct = default)
    {
        var loc = locale.Equals("en", StringComparison.OrdinalIgnoreCase) ? "en" : "tr";

        var list = await _db.GalleryItems.AsNoTracking()
            .Include(g => g.Translations)
            .Where(g => g.IsPublished)
            .OrderBy(g => g.SortOrder)
            .ThenByDescending(g => g.CreatedAt)
            .ToListAsync(ct);

        return Ok(list.Select(g =>
        {
            var tr = g.Translations.FirstOrDefault(t => t.Locale == loc)
                  ?? g.Translations.FirstOrDefault(t => t.Locale == "tr")
                  ?? g.Translations.FirstOrDefault();
            return new PublicGalleryItemDto(
                g.Id,
                _imageStorage.GetUrl(g.StorageKey, ImageSize.Large),
                tr?.Title ?? "",
                tr?.Caption,
                g.SortOrder);
        }).ToList());
    }
}
