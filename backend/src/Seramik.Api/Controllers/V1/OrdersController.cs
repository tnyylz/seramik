using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Seramik.Application.Modules.Orders;

namespace Seramik.Api.Controllers.V1;

[ApiController]
[Route("api/v1")]
public sealed class OrdersController : ControllerBase
{
    private readonly IOrderService _orderService;
    private readonly IAddressService _addressService;

    public OrdersController(IOrderService orderService, IAddressService addressService)
    {
        _orderService = orderService;
        _addressService = addressService;
    }

    [HttpPost("checkout")]
    [AllowAnonymous]
    [EnableRateLimiting("commerce")]
    public async Task<ActionResult<OrderDetailDto>> Checkout(
        [FromBody] CheckoutRequest request,
        CancellationToken ct)
    {
        var userId = GetOptionalUserId();
        var guestToken = Request.Cookies[CartController.GuestTokenCookieName];
        var remoteIp = HttpContext.Connection.RemoteIpAddress?.ToString();
        var userAgent = Request.Headers.UserAgent.ToString();

        var order = await _orderService.CheckoutAsync(userId, guestToken, request, remoteIp, userAgent, ct);
        return Ok(order);
    }

    [HttpGet("orders")]
    [Authorize]
    public async Task<ActionResult<IReadOnlyList<OrderSummaryDto>>> GetMyOrders(CancellationToken ct)
    {
        var userId = GetRequiredUserId();
        return Ok(await _orderService.GetMyOrdersAsync(userId, ct));
    }

    [HttpGet("orders/{orderNumber}")]
    [AllowAnonymous]
    [EnableRateLimiting("commerce")]
    public async Task<ActionResult<OrderDetailDto>> GetOrderByNumber(
        string orderNumber,
        [FromQuery] string? email = null,
        CancellationToken ct = default)
    {
        var userId = GetOptionalUserId();
        var order = await _orderService.GetOrderByNumberAsync(orderNumber, userId, email, ct);
        if (order is null)
        {
            return NotFound();
        }

        return Ok(order);
    }

    [HttpPost("orders/{orderNumber}/cancel")]
    [AllowAnonymous]
    [EnableRateLimiting("commerce")]
    public async Task<IActionResult> CancelPendingOrder(
        string orderNumber,
        [FromQuery] string? email = null,
        CancellationToken ct = default)
    {
        var userId = GetOptionalUserId();
        await _orderService.CancelPendingOrderAsync(orderNumber, userId, email, ct);
        return NoContent();
    }

    [HttpPost("orders/{orderNumber}/refund-request")]
    [AllowAnonymous]
    [EnableRateLimiting("commerce")]
    public async Task<ActionResult<object>> RequestRefund(
        string orderNumber,
        [FromBody] RequestOrderRefundRequest request,
        CancellationToken ct = default)
    {
        var userId = GetOptionalUserId();
        var id = await _orderService.RequestRefundAsync(orderNumber, userId, request, ct);
        return Ok(new { id });
    }

    // --- Adres Defteri ---

    [HttpGet("addresses")]
    [Authorize]
    public async Task<ActionResult<IReadOnlyList<AddressDto>>> GetMyAddresses(CancellationToken ct)
    {
        return Ok(await _addressService.GetMyAddressesAsync(GetRequiredUserId(), ct));
    }

    [HttpPost("addresses")]
    [Authorize]
    public async Task<ActionResult<object>> CreateAddress(
        [FromBody] UpsertAddressRequest request,
        CancellationToken ct)
    {
        var id = await _addressService.CreateAddressAsync(GetRequiredUserId(), request, ct);
        return Created($"/api/v1/addresses/{id}", new { id });
    }

    [HttpPut("addresses/{id:guid}")]
    [Authorize]
    public async Task<IActionResult> UpdateAddress(
        Guid id,
        [FromBody] UpsertAddressRequest request,
        CancellationToken ct)
    {
        await _addressService.UpdateAddressAsync(GetRequiredUserId(), id, request, ct);
        return NoContent();
    }

    [HttpDelete("addresses/{id:guid}")]
    [Authorize]
    public async Task<IActionResult> DeleteAddress(Guid id, CancellationToken ct)
    {
        await _addressService.DeleteAddressAsync(GetRequiredUserId(), id, ct);
        return NoContent();
    }

    private Guid? GetOptionalUserId()
    {
        if (User.Identity?.IsAuthenticated != true) return null;
        return Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;
    }

    private Guid GetRequiredUserId()
    {
        var val = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(val, out var id)
            ? id
            : throw new UnauthorizedAccessException("Geçersiz oturum.");
    }
}
