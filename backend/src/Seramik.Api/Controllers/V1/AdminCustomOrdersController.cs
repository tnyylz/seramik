using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Seramik.Application.Common.Interfaces;
using Seramik.Application.Modules.CustomOrders;
using Seramik.Domain.Modules.CustomOrders;

namespace Seramik.Api.Controllers.V1;

[ApiController]
[Route("api/v1/admin/custom-orders")]
[Authorize(Roles = "Admin,Staff")]
public sealed class AdminCustomOrdersController : ControllerBase
{
    private readonly ICustomOrderService _service;
    private readonly IAuditLogService _audit;

    public AdminCustomOrdersController(ICustomOrderService service, IAuditLogService audit)
    {
        _service = service;
        _audit = audit;
    }

    [HttpGet]
    public async Task<ActionResult<PagedCustomOrderListDto>> List(
        [FromQuery] CustomOrderStatus? status,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        return Ok(await _service.ListAllAsync(status, page, pageSize, ct));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<CustomOrderDetailDto>> GetById(Guid id, CancellationToken ct)
    {
        return Ok(await _service.GetDetailAsync(id, GetUserId(), isAdminOrStaff: true, ct));
    }

    [HttpPost("{id:guid}/status")]
    public async Task<ActionResult<CustomOrderDetailDto>> ChangeStatus(
        Guid id,
        [FromBody] UpdateCustomOrderStatusRequest dto,
        CancellationToken ct)
    {
        var res = await _service.ChangeStatusAsync(id, dto, GetUserId(), ct);
        await _audit.LogAsync("ChangeStatus", "CustomOrder", id.ToString(), null, new { dto.NewStatus, dto.Note }, ct);
        return Ok(res);
    }

    [HttpPost("{id:guid}/quotes")]
    public async Task<ActionResult<CustomOrderDetailDto>> CreateQuote(
        Guid id,
        [FromBody] CreateCustomOrderQuoteDto dto,
        CancellationToken ct)
    {
        var res = await _service.CreateOrReviseQuoteAsync(id, dto, GetUserId(), isRevision: false, ct);
        await _audit.LogAsync("CreateQuote", "CustomOrder", id.ToString(), null, dto, ct);
        return Ok(res);
    }

    [HttpPut("{id:guid}/quotes/revise")]
    public async Task<ActionResult<CustomOrderDetailDto>> ReviseQuote(
        Guid id,
        [FromBody] CreateCustomOrderQuoteDto dto,
        CancellationToken ct)
    {
        var res = await _service.CreateOrReviseQuoteAsync(id, dto, GetUserId(), isRevision: true, ct);
        await _audit.LogAsync("ReviseQuote", "CustomOrder", id.ToString(), null, dto, ct);
        return Ok(res);
    }

    [HttpPost("{id:guid}/notes")]
    public async Task<ActionResult<CustomOrderDetailDto>> AddNote(
        Guid id,
        [FromBody] AddCustomOrderAdminNoteRequest dto,
        CancellationToken ct)
    {
        var res = await _service.AddAdminNoteAsync(id, dto.Note, GetUserId(), ct);
        await _audit.LogAsync("AddNote", "CustomOrder", id.ToString(), null, dto, ct);
        return Ok(res);
    }

    private Guid GetUserId()
    {
        var raw = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(raw, out var id)
            ? id
            : throw new UnauthorizedAccessException("Oturum geçersiz.");
    }
}
