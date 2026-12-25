using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Seramik.Application.Modules.GiftCards;

namespace Seramik.Api.Controllers.V1;

[ApiController]
[Route("api/v1/gift-cards")]
public sealed class GiftCardsController : ControllerBase
{
    private readonly IGiftCardService _service;

    public GiftCardsController(IGiftCardService service)
    {
        _service = service;
    }

    [HttpPost("purchase")]
    [AllowAnonymous]
    [EnableRateLimiting("commerce")]
    public async Task<ActionResult<PurchaseGiftCardResponse>> Purchase(
        [FromBody] PurchaseGiftCardRequest req,
        CancellationToken ct)
    {
        Guid? userId = User.Identity?.IsAuthenticated == true &&
                       Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var uid)
            ? uid
            : null;
        return Ok(await _service.PurchaseAsync(userId, req, ct));
    }

    [HttpPost("check")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<ActionResult<GiftCardBalanceDto>> CheckBalance(
        [FromBody] CheckGiftCardRequest req,
        CancellationToken ct)
    {
        return Ok(await _service.CheckBalanceAsync(req.Code, ct));
    }

    [HttpPost("/api/v1/discounts/validate")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<ActionResult<DiscountValidationDto>> ValidateDiscount(
        [FromBody] ValidateDiscountRequest req,
        CancellationToken ct)
    {
        return Ok(await _service.ValidateDiscountAsync(req.Code, req.Subtotal, ct));
    }
}
