using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Seramik.Application.Common.Interfaces;
using Seramik.Application.Modules.Admin;
using Seramik.Application.Modules.Catalog;
using Seramik.Domain.Modules.Content;

namespace Seramik.Api.Controllers.V1;

[ApiController]
[Route("api/v1/admin/content")]
[Authorize(Roles = "Admin,Staff")]
public sealed class AdminContentController : ControllerBase
{
    private readonly IAppDbContext _db;
    private readonly IImageStorage _imageStorage;
    private readonly IAuditLogService _audit;

    public AdminContentController(IAppDbContext db, IImageStorage imageStorage, IAuditLogService audit)
    {
        _db = db;
        _imageStorage = imageStorage;
        _audit = audit;
    }

    // --- Pages ---
    [HttpGet("pages")]
    public async Task<ActionResult<IReadOnlyList<AdminPageDto>>> ListPages(CancellationToken ct)
    {
        var pages = await _db.Pages.AsNoTracking().Include(p => p.Translations).OrderBy(p => p.Slug).ToListAsync(ct);
        return Ok(pages.Select(p => new AdminPageDto(
            p.Id,
            p.Slug,
            p.IsPublished,
            p.PublishedAt,
            p.Translations.Select(t => new PageTranslationInput(t.Locale, t.Title, t.Body, t.MetaTitle, t.MetaDescription)).ToList())).ToList());
    }

    [HttpPost("pages")]
    public async Task<ActionResult<AdminPageDto>> CreatePage([FromBody] UpsertPageRequest req, CancellationToken ct)
    {
        var page = new Page
        {
            Slug = req.Slug.Trim().ToLowerInvariant(),
            IsPublished = req.IsPublished,
            PublishedAt = req.IsPublished ? DateTimeOffset.UtcNow : null,
            Translations = req.Translations.Select(t => new PageTranslation
            {
                Locale = t.Locale.ToLowerInvariant(),
                Title = t.Title.Trim(),
                Body = t.Body,
                MetaTitle = t.MetaTitle,
                MetaDescription = t.MetaDescription
            }).ToList()
        };
        _db.Pages.Add(page);
        await _db.SaveChangesAsync(ct);
        await _audit.LogAsync("Create", "Page", page.Id.ToString(), null, new { page.Slug, page.IsPublished }, ct);
        return Ok(new AdminPageDto(page.Id, page.Slug, page.IsPublished, page.PublishedAt, req.Translations));
    }

    [HttpPut("pages/{id:guid}")]
    public async Task<IActionResult> UpdatePage(Guid id, [FromBody] UpsertPageRequest req, CancellationToken ct)
    {
        var page = await _db.Pages.Include(p => p.Translations).FirstOrDefaultAsync(p => p.Id == id, ct);
        if (page is null) return NotFound();

        page.Slug = req.Slug.Trim().ToLowerInvariant();
        page.IsPublished = req.IsPublished;
        page.PublishedAt ??= req.IsPublished ? DateTimeOffset.UtcNow : null;

        foreach (var t in req.Translations)
        {
            var loc = t.Locale.ToLowerInvariant();
            var existing = page.Translations.FirstOrDefault(x => x.Locale == loc);
            if (existing is null)
            {
                page.Translations.Add(new PageTranslation
                {
                    Locale = loc,
                    Title = t.Title.Trim(),
                    Body = t.Body,
                    MetaTitle = t.MetaTitle,
                    MetaDescription = t.MetaDescription
                });
            }
            else
            {
                existing.Title = t.Title.Trim();
                existing.Body = t.Body;
                existing.MetaTitle = t.MetaTitle;
                existing.MetaDescription = t.MetaDescription;
            }
        }

        await _db.SaveChangesAsync(ct);
        await _audit.LogAsync("Update", "Page", id.ToString(), null, new { page.Slug, page.IsPublished }, ct);
        return NoContent();
    }

    [HttpDelete("pages/{id:guid}")]
    public async Task<IActionResult> DeletePage(Guid id, CancellationToken ct)
    {
        var page = await _db.Pages.FirstOrDefaultAsync(p => p.Id == id, ct);
        if (page is null) return NotFound();
        page.IsDeleted = true;
        page.IsPublished = false;
        await _db.SaveChangesAsync(ct);
        await _audit.LogAsync("Delete", "Page", id.ToString(), null, new { isDeleted = true }, ct);
        return NoContent();
    }

    // --- Blog ---
    [HttpGet("blog")]
    public async Task<ActionResult<PagedResult<AdminBlogPostDto>>> ListBlog([FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var q = _db.BlogPosts.AsNoTracking().Include(b => b.Translations).OrderByDescending(b => b.CreatedAt);
        var total = await q.CountAsync(ct);
        var list = await q.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);

        var items = list.Select(b => new AdminBlogPostDto(
            b.Id,
            string.IsNullOrEmpty(b.FeaturedImageStorageKey) ? null : _imageStorage.GetUrl(b.FeaturedImageStorageKey, ImageSize.Small),
            b.IsPublished,
            b.PublishedAt,
            b.Translations.Select(t => new BlogPostTranslationInput(t.Locale, t.Title, t.Slug, t.Excerpt, t.Body, t.MetaTitle, t.MetaDescription)).ToList())).ToList();

        return Ok(new PagedResult<AdminBlogPostDto>(items, total, page, pageSize));
    }

    [HttpPost("blog")]
    public async Task<ActionResult<object>> CreateBlogPost([FromBody] UpsertBlogPostRequest req, CancellationToken ct)
    {
        var authorId = Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var uid) ? uid : Guid.Empty;
        var post = new BlogPost
        {
            AuthorId = authorId,
            IsPublished = req.IsPublished,
            PublishedAt = req.PublishedAt ?? (req.IsPublished ? DateTimeOffset.UtcNow : null),
            Translations = req.Translations.Select(t => new BlogPostTranslation
            {
                Locale = t.Locale.ToLowerInvariant(),
                Title = t.Title.Trim(),
                Slug = t.Slug.Trim().ToLowerInvariant(),
                Excerpt = t.Excerpt,
                Body = t.Body,
                MetaTitle = t.MetaTitle,
                MetaDescription = t.MetaDescription
            }).ToList()
        };
        _db.BlogPosts.Add(post);
        await _db.SaveChangesAsync(ct);
        await _audit.LogAsync("Create", "BlogPost", post.Id.ToString(), null, new { post.IsPublished }, ct);
        return Ok(new { post.Id });
    }

    [HttpPut("blog/{id:guid}")]
    public async Task<IActionResult> UpdateBlogPost(Guid id, [FromBody] UpsertBlogPostRequest req, CancellationToken ct)
    {
        var post = await _db.BlogPosts.Include(b => b.Translations).FirstOrDefaultAsync(b => b.Id == id, ct);
        if (post is null) return NotFound();

        post.IsPublished = req.IsPublished;
        post.PublishedAt = req.PublishedAt ?? post.PublishedAt ?? (req.IsPublished ? DateTimeOffset.UtcNow : null);

        foreach (var t in req.Translations)
        {
            var loc = t.Locale.ToLowerInvariant();
            var existing = post.Translations.FirstOrDefault(x => x.Locale == loc);
            if (existing is null)
            {
                post.Translations.Add(new BlogPostTranslation
                {
                    Locale = loc,
                    Title = t.Title.Trim(),
                    Slug = t.Slug.Trim().ToLowerInvariant(),
                    Excerpt = t.Excerpt,
                    Body = t.Body,
                    MetaTitle = t.MetaTitle,
                    MetaDescription = t.MetaDescription
                });
            }
            else
            {
                existing.Title = t.Title.Trim();
                existing.Slug = t.Slug.Trim().ToLowerInvariant();
                existing.Excerpt = t.Excerpt;
                existing.Body = t.Body;
                existing.MetaTitle = t.MetaTitle;
                existing.MetaDescription = t.MetaDescription;
            }
        }

        await _db.SaveChangesAsync(ct);
        await _audit.LogAsync("Update", "BlogPost", id.ToString(), null, new { post.IsPublished }, ct);
        return NoContent();
    }

    [HttpPost("blog/{id:guid}/cover")]
    [RequestSizeLimit(10 * 1024 * 1024)]
    public async Task<ActionResult<object>> UploadBlogCover(Guid id, IFormFile file, CancellationToken ct)
    {
        var post = await _db.BlogPosts.FirstOrDefaultAsync(b => b.Id == id, ct);
        if (post is null) return NotFound();
        if (file is null || file.Length == 0) return BadRequest();

        await using var stream = file.OpenReadStream();
        var stored = await _imageStorage.UploadAsync(stream, file.FileName, ct);
        post.FeaturedImageStorageKey = stored.StorageKey;
        await _db.SaveChangesAsync(ct);
        await _audit.LogAsync("UploadCover", "BlogPost", id.ToString(), null, new { stored.StorageKey }, ct);
        return Ok(new { coverUrl = _imageStorage.GetUrl(stored.StorageKey, ImageSize.Medium) });
    }

    [HttpDelete("blog/{id:guid}")]
    public async Task<IActionResult> DeleteBlogPost(Guid id, CancellationToken ct)
    {
        var post = await _db.BlogPosts.FirstOrDefaultAsync(b => b.Id == id, ct);
        if (post is null) return NotFound();
        post.IsDeleted = true;
        post.IsPublished = false;
        await _db.SaveChangesAsync(ct);
        await _audit.LogAsync("Delete", "BlogPost", id.ToString(), null, new { isDeleted = true }, ct);
        return NoContent();
    }

    // --- Gallery ---
    [HttpGet("gallery")]
    public async Task<ActionResult<IReadOnlyList<AdminGalleryItemDto>>> ListGallery(CancellationToken ct)
    {
        var list = await _db.GalleryItems.AsNoTracking()
            .Include(g => g.Translations)
            .OrderBy(g => g.SortOrder)
            .ThenByDescending(g => g.CreatedAt)
            .ToListAsync(ct);

        return Ok(list.Select(g => new AdminGalleryItemDto(
            g.Id,
            _imageStorage.GetUrl(g.StorageKey, ImageSize.Small),
            g.SortOrder,
            g.IsPublished,
            g.Translations.Select(t => new GalleryTranslationInput(t.Locale, t.Title, t.Caption)).ToList())).ToList());
    }

    [HttpPost("gallery")]
    [RequestSizeLimit(10 * 1024 * 1024)]
    public async Task<ActionResult<AdminGalleryItemDto>> CreateGalleryItem(
        IFormFile file,
        [FromForm] string titleTr,
        [FromForm] string? titleEn,
        [FromForm] string? captionTr,
        [FromForm] int sortOrder = 0,
        [FromForm] bool isPublished = true,
        CancellationToken ct = default)
    {
        if (file is null || file.Length == 0) return BadRequest();
        await using var stream = file.OpenReadStream();
        var stored = await _imageStorage.UploadAsync(stream, file.FileName, ct);

        var item = new GalleryItem
        {
            StorageKey = stored.StorageKey,
            SortOrder = sortOrder,
            IsPublished = isPublished,
            Translations =
            [
                new GalleryItemTranslation { Locale = "tr", Title = titleTr.Trim(), Caption = captionTr }
            ]
        };
        if (!string.IsNullOrWhiteSpace(titleEn))
        {
            item.Translations.Add(new GalleryItemTranslation { Locale = "en", Title = titleEn.Trim() });
        }

        _db.GalleryItems.Add(item);
        await _db.SaveChangesAsync(ct);
        await _audit.LogAsync("Create", "GalleryItem", item.Id.ToString(), null, new { sortOrder, isPublished }, ct);

        return Ok(new AdminGalleryItemDto(
            item.Id,
            _imageStorage.GetUrl(item.StorageKey, ImageSize.Small),
            item.SortOrder,
            item.IsPublished,
            item.Translations.Select(t => new GalleryTranslationInput(t.Locale, t.Title, t.Caption)).ToList()));
    }

    [HttpPut("gallery/{id:guid}")]
    public async Task<IActionResult> UpdateGalleryItem(Guid id, [FromBody] UpdateGalleryItemRequest req, CancellationToken ct)
    {
        var item = await _db.GalleryItems.Include(g => g.Translations).FirstOrDefaultAsync(g => g.Id == id, ct);
        if (item is null) return NotFound();

        item.SortOrder = req.SortOrder;
        item.IsPublished = req.IsPublished;
        foreach (var t in req.Translations)
        {
            var loc = t.Locale.ToLowerInvariant();
            var existing = item.Translations.FirstOrDefault(x => x.Locale == loc);
            if (existing is null)
                item.Translations.Add(new GalleryItemTranslation { Locale = loc, Title = t.Title.Trim(), Caption = t.Caption });
            else
            {
                existing.Title = t.Title.Trim();
                existing.Caption = t.Caption;
            }
        }

        await _db.SaveChangesAsync(ct);
        await _audit.LogAsync("Update", "GalleryItem", id.ToString(), null, new { req.SortOrder, req.IsPublished }, ct);
        return NoContent();
    }

    [HttpDelete("gallery/{id:guid}")]
    public async Task<IActionResult> DeleteGalleryItem(Guid id, CancellationToken ct)
    {
        var item = await _db.GalleryItems.FirstOrDefaultAsync(g => g.Id == id, ct);
        if (item is null) return NotFound();
        item.IsDeleted = true;
        item.IsPublished = false;
        await _db.SaveChangesAsync(ct);
        await _audit.LogAsync("Delete", "GalleryItem", id.ToString(), null, new { isDeleted = true }, ct);
        return NoContent();
    }
}
