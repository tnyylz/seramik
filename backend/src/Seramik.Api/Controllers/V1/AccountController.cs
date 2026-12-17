using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Seramik.Application.Common.Interfaces;

namespace Seramik.Api.Controllers.V1;

[ApiController]
[Route("api/v1/account")]
[Authorize]
public sealed class AccountController : ControllerBase
{
    private readonly IAppDbContext _db;

    public AccountController(IAppDbContext db)
    {
        _db = db;
    }

    [HttpGet("orders")]
    public async Task<IActionResult> GetMyOrders(CancellationToken ct)
    {
        var userId = GetRequiredUserId();
        var orders = await _db.Orders
            .AsNoTracking()
            .Where(o => o.UserId == userId)
            .OrderByDescending(o => o.CreatedAt)
            .Select(o => new
            {
                o.Id,
                o.OrderNumber,
                o.Status,
                o.TotalAmount,
                o.Currency,
                o.CreatedAt
            })
            .ToListAsync(ct);

        return Ok(orders);
    }

    [HttpGet("orders/{orderId:guid}")]
    public async Task<IActionResult> GetMyOrderDetail(Guid orderId, CancellationToken ct)
    {
        var userId = GetRequiredUserId();

        // IDOR kontrolü: yalnızca oturum açan kullanıcının kendi siparişi döner
        var order = await _db.Orders
            .AsNoTracking()
            .Where(o => o.Id == orderId && o.UserId == userId)
            .Select(o => new
            {
                o.Id,
                o.OrderNumber,
                o.Status,
                o.TotalAmount,
                o.Currency,
                o.CreatedAt
            })
            .FirstOrDefaultAsync(ct);

        if (order is null)
        {
            return NotFound();
        }

        return Ok(order);
    }

    [HttpGet("bookings")]
    public async Task<IActionResult> GetMyBookings(CancellationToken ct)
    {
        var userId = GetRequiredUserId();
        var bookings = await _db.Bookings
            .AsNoTracking()
            .Where(b => b.UserId == userId)
            .OrderByDescending(b => b.CreatedAt)
            .Select(b => new
            {
                b.Id,
                b.Status,
                b.PartySize,
                b.PriceSnapshot,
                b.Currency,
                b.CreatedAt
            })
            .ToListAsync(ct);

        return Ok(bookings);
    }

    [HttpGet("favorites")]
    public async Task<IActionResult> GetMyFavorites(CancellationToken ct)
    {
        var userId = GetRequiredUserId();
        var favorites = await _db.Favorites
            .AsNoTracking()
            .Where(f => f.UserId == userId)
            .OrderByDescending(f => f.CreatedAt)
            .Select(f => new
            {
                f.Id,
                f.ProductId,
                f.CreatedAt
            })
            .ToListAsync(ct);

        return Ok(favorites);
    }

    private Guid GetRequiredUserId()
    {
        var val = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(val, out var id)
            ? id
            : throw new UnauthorizedAccessException("Geçersiz oturum.");
    }
}
