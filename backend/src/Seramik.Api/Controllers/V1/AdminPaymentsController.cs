using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Seramik.Application.Common.Interfaces;
using Seramik.Application.Modules.Admin;
using Seramik.Application.Modules.Catalog;
using Seramik.Domain.Modules.Payments;

namespace Seramik.Api.Controllers.V1;

[ApiController]
[Route("api/v1/admin/payments")]
[Authorize(Roles = "Admin,Staff")]
public sealed class AdminPaymentsController : ControllerBase
{
    private readonly IAdminPaymentService _service;
    private readonly IAuditLogService _audit;

    public AdminPaymentsController(IAdminPaymentService service, IAuditLogService audit)
    {
        _service = service;
        _audit = audit;
    }

    [HttpGet]
    public async Task<ActionResult<PagedResult<AdminPaymentListItemDto>>> ListPayments(
        [FromQuery] PaymentStatus? status,
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        return Ok(await _service.GetPaymentsAsync(status, search, page, pageSize, ct));
    }

    [HttpGet("{paymentId:guid}/events")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<IReadOnlyList<AdminPaymentEventDto>>> GetPaymentEvents(
        Guid paymentId,
        CancellationToken ct)
    {
        return Ok(await _service.GetPaymentEventsAsync(paymentId, ct));
    }

    [HttpGet("refunds")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<PagedResult<AdminRefundListItemDto>>> ListRefunds(
        [FromQuery] RefundStatus? status,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        return Ok(await _service.GetRefundsAsync(status, page, pageSize, ct));
    }

    [HttpPost("refunds/{refundId:guid}/approve")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<AdminRefundActionResultDto>> ApproveRefund(
        Guid refundId,
        CancellationToken ct)
    {
        var remoteIp = HttpContext.Connection.RemoteIpAddress?.ToString();
        var result = await _service.ApproveRefundAsync(refundId, GetUserId(), remoteIp, ct);
        await _audit.LogAsync("ApproveRefund", "PaymentRefund", refundId.ToString(), null, result, ct);
        return Ok(result);
    }

    private Guid GetUserId()
    {
        var raw = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(raw, out var id)
            ? id
            : throw new UnauthorizedAccessException("Oturum geçersiz.");
    }
}
