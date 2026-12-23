using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Seramik.Application.Common.Interfaces;
using Seramik.Domain.Modules.Notifications;

namespace Seramik.Api.Controllers.V1;

public sealed record BackInStockRequest(Guid? ProductVariantId, string? Email);

[ApiController]
[Route("api/v1/products/{productId:guid}/back-in-stock")]
public sealed class BackInStockController : ControllerBase
{
    private readonly IAppDbContext _db;

    public BackInStockController(IAppDbContext db)
    {
        _db = db;
    }

    [HttpPost]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> Subscribe(Guid productId, [FromBody] BackInStockRequest req, CancellationToken ct)
    {
        Guid? userId = User.Identity?.IsAuthenticated == true &&
                       Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var uid)
            ? uid
            : null;

        var email = (req.Email ?? User.FindFirstValue(ClaimTypes.Email))?.Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(email) || !email.Contains('@'))
        {
            return BadRequest(new ProblemDetails { Status = 400, Title = "Geçersiz e-posta", Detail = "Geçerli bir e-posta adresi giriniz." });
        }

        if (!await _db.Products.AnyAsync(p => p.Id == productId && p.IsActive, ct))
        {
            return NotFound();
        }

        var alreadySubscribed = await _db.BackInStockSubscriptions.AnyAsync(s =>
            s.ProductId == productId &&
            s.ProductVariantId == req.ProductVariantId &&
            !s.IsNotified &&
            ((userId.HasValue && s.UserId == userId.Value) || s.GuestEmail == email), ct);

        if (!alreadySubscribed)
        {
            _db.BackInStockSubscriptions.Add(new BackInStockSubscription
            {
                ProductId = productId,
                ProductVariantId = req.ProductVariantId,
                UserId = userId,
                GuestEmail = email,
                IsNotified = false
            });
            await _db.SaveChangesAsync(ct);
        }

        return Ok(new { subscribed = true });
    }
}
