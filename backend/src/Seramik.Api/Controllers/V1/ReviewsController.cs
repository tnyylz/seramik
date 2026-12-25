using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Seramik.Application.Common.Interfaces;
using Seramik.Application.Common.Security;
using Seramik.Application.Modules.Admin;
using Seramik.Domain.Modules.Reviews;

namespace Seramik.Api.Controllers.V1;

[ApiController]
[Route("api/v1/products/{productId:guid}/reviews")]
public sealed class ReviewsController : ControllerBase
{
    private readonly IAppDbContext _db;

    public ReviewsController(IAppDbContext db)
    {
        _db = db;
    }

    [HttpGet]
    [AllowAnonymous]
    public async Task<ActionResult<IReadOnlyList<PublicReviewDto>>> GetApproved(Guid productId, CancellationToken ct)
    {
        var list = await _db.Reviews.AsNoTracking()
            .Where(r => r.ProductId == productId && r.Status == ReviewStatus.Approved)
            .OrderByDescending(r => r.CreatedAt)
            .Take(50)
            .ToListAsync(ct);

        return Ok(list.Select(r => new PublicReviewDto(
            r.Id,
            r.Rating,
            MarkdownSanitizer.SanitizePlainText(r.Title),
            MarkdownSanitizer.SanitizePlainText(r.Body),
            MarkdownSanitizer.SanitizePlainText(r.DisplayName),
            r.CreatedAt)).ToList());
    }

    [HttpPost]
    [Authorize]
    [EnableRateLimiting("reviews")]
    public async Task<ActionResult<object>> Create(
        Guid productId,
        [FromBody] CreateReviewRequest request,
        CancellationToken ct)
    {
        if (request.Rating is < 1 or > 5 || string.IsNullOrWhiteSpace(request.Body))
        {
            return BadRequest(new ProblemDetails { Status = 400, Title = "Geçersiz yorum", Detail = "Puan 1-5 arası ve yorum metni zorunludur." });
        }

        var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(userIdStr, out var userId)) return Unauthorized();

        var alreadyReviewed = await _db.Reviews.AsNoTracking()
            .AnyAsync(r => r.ProductId == productId && r.UserId == userId, ct);
        if (alreadyReviewed)
        {
            return Conflict(new ProblemDetails
            {
                Status = 409,
                Title = "Mükerrer yorum",
                Detail = "Bu ürün için zaten bir değerlendirme gönderdiniz."
            });
        }

        var displayName = User.FindFirstValue(ClaimTypes.Name) ?? "Müşteri";

        var review = new Review
        {
            ProductId = productId,
            UserId = userId,
            Rating = request.Rating,
            Title = request.Title?.Trim(),
            Body = request.Body.Trim(),
            DisplayName = displayName,
            Status = ReviewStatus.Pending
        };

        _db.Reviews.Add(review);
        await _db.SaveChangesAsync(ct);
        return Created($"/api/v1/products/{productId}/reviews", new { review.Id });
    }
}
