using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Seramik.Application.Common.Interfaces;
using Seramik.Application.Common.Security;
using Seramik.Application.Modules.Admin;
using Seramik.Application.Modules.Catalog;
using Seramik.Domain.Modules.Reviews;

namespace Seramik.Api.Controllers.V1;

[ApiController]
[Route("api/v1/admin/reviews")]
[Authorize(Roles = "Admin,Staff")]
public sealed class AdminReviewsController : ControllerBase
{
    private readonly IAppDbContext _db;
    private readonly IAuditLogService _audit;

    public AdminReviewsController(IAppDbContext db, IAuditLogService audit)
    {
        _db = db;
        _audit = audit;
    }

    [HttpGet]
    public async Task<ActionResult<PagedResult<AdminReviewDto>>> List(
        [FromQuery] ReviewStatus? status,
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var q = _db.Reviews.AsNoTracking().AsQueryable();
        if (status.HasValue) q = q.Where(r => r.Status == status.Value);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            q = q.Where(r => r.Body.ToLower().Contains(term) || r.DisplayName.ToLower().Contains(term));
        }

        var total = await q.CountAsync(ct);
        var reviews = await q.OrderByDescending(r => r.CreatedAt).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);

        var prodIds = reviews.Select(r => r.ProductId).Distinct().ToList();
        var prodNames = prodIds.Count > 0
            ? await _db.ProductTranslations.AsNoTracking()
                .Where(t => prodIds.Contains(t.ProductId) && t.Locale == "tr")
                .ToDictionaryAsync(t => t.ProductId, t => t.Name, ct)
            : [];

        var items = reviews.Select(r => new AdminReviewDto(
            r.Id,
            r.ProductId,
            prodNames.GetValueOrDefault(r.ProductId, "-"),
            r.UserId,
            r.Rating,
            MarkdownSanitizer.SanitizePlainText(r.Title),
            MarkdownSanitizer.SanitizePlainText(r.Body),
            MarkdownSanitizer.SanitizePlainText(r.DisplayName),
            r.Status,
            r.RejectionReason,
            r.CreatedAt)).ToList();

        return Ok(new PagedResult<AdminReviewDto>(items, total, page, pageSize));
    }

    [HttpPost("{id:guid}/approve")]
    public async Task<IActionResult> Approve(Guid id, CancellationToken ct)
    {
        var review = await _db.Reviews.FirstOrDefaultAsync(r => r.Id == id, ct);
        if (review is null) return NotFound();

        var before = review.Status;
        review.Status = ReviewStatus.Approved;
        review.ApprovedByUserId = Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var uid) ? uid : null;
        review.ApprovedAt = DateTimeOffset.UtcNow;
        review.RejectionReason = null;

        await _db.SaveChangesAsync(ct);
        await _audit.LogAsync("Approve", "Review", id.ToString(), new { status = before }, new { status = review.Status }, ct);
        return NoContent();
    }

    [HttpPost("{id:guid}/reject")]
    public async Task<IActionResult> Reject(Guid id, [FromBody] RejectReviewRequest? request, CancellationToken ct)
    {
        var review = await _db.Reviews.FirstOrDefaultAsync(r => r.Id == id, ct);
        if (review is null) return NotFound();

        var before = review.Status;
        review.Status = ReviewStatus.Rejected;
        review.RejectionReason = request?.Reason?.Trim();

        await _db.SaveChangesAsync(ct);
        await _audit.LogAsync("Reject", "Review", id.ToString(), new { status = before }, new { status = review.Status, review.RejectionReason }, ct);
        return NoContent();
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var review = await _db.Reviews.FirstOrDefaultAsync(r => r.Id == id, ct);
        if (review is null) return NotFound();

        review.IsDeleted = true;
        await _db.SaveChangesAsync(ct);
        await _audit.LogAsync("Delete", "Review", id.ToString(), null, new { isDeleted = true }, ct);
        return NoContent();
    }
}
