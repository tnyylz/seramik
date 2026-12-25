using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Seramik.Application.Modules.Payments;

namespace Seramik.Api.Controllers.V1;

[ApiController]
[Route("api/v1/payments/iyzico")]
public sealed class PaymentsController : ControllerBase
{
    private readonly IPaymentService _paymentService;
    private readonly IConfiguration _configuration;

    public PaymentsController(IPaymentService paymentService, IConfiguration configuration)
    {
        _paymentService = paymentService;
        _configuration = configuration;
    }

    [HttpPost("initialize")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<ActionResult<InitializeIyzicoResponse>> Initialize(
        [FromBody] InitializeIyzicoRequest request,
        CancellationToken ct)
    {
        Guid? userId = User.Identity?.IsAuthenticated == true &&
                       Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var parsed)
            ? parsed
            : null;
        var remoteIp = HttpContext.Connection.RemoteIpAddress?.ToString();

        var result = await _paymentService.InitializeIyzicoAsync(request, userId, remoteIp, ct);
        return Ok(result);
    }

    [HttpPost("callback")]
    [AllowAnonymous]
    [IgnoreAntiforgeryToken]
    public async Task<IActionResult> Callback(
        [FromForm] string token,
        CancellationToken ct)
    {
        var frontendBase = (_configuration["Frontend:BaseUrl"]
            ?? _configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()?.FirstOrDefault()
            ?? "http://localhost:3000").TrimEnd('/');

        try
        {
            var remoteIp = HttpContext.Connection.RemoteIpAddress?.ToString();
            var result = await _paymentService.HandleIyzicoCallbackAsync(token, remoteIp, ct);

            var statusParam = result.Paid ? "success" : "failed";
            var pathSegment = result.TargetType == "booking" ? "randevu" : "siparis";
            return Redirect($"{frontendBase}/{result.Locale}/{pathSegment}/{result.ReferenceNumber}?payment={statusParam}");
        }
        catch
        {
            return Redirect($"{frontendBase}/tr/odeme?payment=error");
        }
    }
}
