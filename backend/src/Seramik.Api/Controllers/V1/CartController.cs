using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Seramik.Application.Modules.Cart;

namespace Seramik.Api.Controllers.V1;

[ApiController]
[Route("api/v1/cart")]
[AllowAnonymous]
public sealed class CartController : ControllerBase
{
    public const string GuestTokenCookieName = "guest_token";

    private readonly ICartService _cartService;
    private readonly IHostEnvironment _env;

    public CartController(ICartService cartService, IHostEnvironment env)
    {
        _cartService = cartService;
        _env = env;
    }

    [HttpGet]
    public async Task<ActionResult<CartDto>> GetCart(
        [FromQuery] string locale = "tr",
        CancellationToken ct = default)
    {
        var userId = GetOptionalUserId();
        var guestToken = Request.Cookies[GuestTokenCookieName];
        var cart = await _cartService.GetCartAsync(userId, guestToken, locale, ct);
        return Ok(cart);
    }

    [HttpPost("items")]
    [EnableRateLimiting("commerce")]
    public async Task<ActionResult<CartDto>> AddItem(
        [FromBody] AddCartItemRequest request,
        [FromQuery] string locale = "tr",
        CancellationToken ct = default)
    {
        var userId = GetOptionalUserId();
        var guestToken = userId.HasValue ? null : EnsureGuestTokenCookie();
        var cart = await _cartService.AddItemAsync(userId, guestToken, request, locale, ct);
        return Ok(cart);
    }

    [HttpPatch("items/{id:guid}")]
    [EnableRateLimiting("commerce")]
    public async Task<ActionResult<CartDto>> UpdateItemQuantity(
        Guid id,
        [FromBody] UpdateCartItemRequest request,
        [FromQuery] string locale = "tr",
        CancellationToken ct = default)
    {
        var userId = GetOptionalUserId();
        var guestToken = Request.Cookies[GuestTokenCookieName];
        var cart = await _cartService.UpdateItemQuantityAsync(userId, guestToken, id, request.Quantity, locale, ct);
        return Ok(cart);
    }

    [HttpDelete("items/{id:guid}")]
    [EnableRateLimiting("commerce")]
    public async Task<ActionResult<CartDto>> RemoveItem(
        Guid id,
        [FromQuery] string locale = "tr",
        CancellationToken ct = default)
    {
        var userId = GetOptionalUserId();
        var guestToken = Request.Cookies[GuestTokenCookieName];
        var cart = await _cartService.RemoveItemAsync(userId, guestToken, id, locale, ct);
        return Ok(cart);
    }

    private Guid? GetOptionalUserId()
    {
        if (User.Identity?.IsAuthenticated != true) return null;
        return Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;
    }

    private string EnsureGuestTokenCookie()
    {
        if (Request.Cookies.TryGetValue(GuestTokenCookieName, out var existing) && !string.IsNullOrWhiteSpace(existing))
        {
            return existing;
        }

        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
        Response.Cookies.Append(GuestTokenCookieName, token, new CookieOptions
        {
            HttpOnly = true,
            SameSite = SameSiteMode.Lax,
            Secure = !_env.IsDevelopment(),
            Expires = DateTimeOffset.UtcNow.AddDays(7)
        });
        return token;
    }
}
