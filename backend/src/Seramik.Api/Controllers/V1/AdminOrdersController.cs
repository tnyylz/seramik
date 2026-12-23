using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Seramik.Application.Common.Interfaces;
using Seramik.Application.Modules.Admin;
using Seramik.Application.Modules.Catalog;
using Seramik.Domain.Modules.Orders;

namespace Seramik.Api.Controllers.V1;

[ApiController]
[Route("api/v1/admin/orders")]
[Authorize(Roles = "Admin,Staff")]
public sealed class AdminOrdersController : ControllerBase
{
    private readonly IAdminOrderService _service;
    private readonly IAuditLogService _audit;

    public AdminOrdersController(IAdminOrderService service, IAuditLogService audit)
    {
        _service = service;
        _audit = audit;
    }

    [HttpGet]
    public async Task<ActionResult<PagedResult<AdminOrderListItemDto>>> List(
        [FromQuery] OrderStatus? status,
        [FromQuery] DateTimeOffset? from,
        [FromQuery] DateTimeOffset? to,
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        return Ok(await _service.GetOrdersAsync(status, from, to, search, page, pageSize, ct));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<AdminOrderDetailDto>> GetById(Guid id, CancellationToken ct)
    {
        var order = await _service.GetOrderByIdAsync(id, ct);
        return order is null ? NotFound() : Ok(order);
    }

    [HttpPost("{id:guid}/status")]
    public async Task<ActionResult<AdminOrderDetailDto>> ChangeStatus(
        Guid id,
        [FromBody] UpdateAdminOrderStatusRequest request,
        CancellationToken ct)
    {
        var before = await _service.GetOrderByIdAsync(id, ct);
        var updated = await _service.ChangeStatusAsync(id, request, GetUserId(), ct);
        await _audit.LogAsync("ChangeStatus", "Order", id.ToString(), new { before?.Status }, new { updated.Status, request.Note }, ct);
        return Ok(updated);
    }

    [HttpPost("{id:guid}/shipment")]
    public async Task<ActionResult<AdminOrderDetailDto>> UpsertShipment(
        Guid id,
        [FromBody] UpsertShipmentRequest request,
        CancellationToken ct)
    {
        var updated = await _service.UpsertShipmentAsync(id, request, GetUserId(), ct);
        await _audit.LogAsync("UpsertShipment", "Order", id.ToString(), null, request, ct);
        return Ok(updated);
    }

    [HttpPost("{id:guid}/notes")]
    public async Task<ActionResult<AdminOrderDetailDto>> AddNote(
        Guid id,
        [FromBody] AddOrderAdminNoteRequest request,
        CancellationToken ct)
    {
        var updated = await _service.AddNoteAsync(id, request.Note, GetUserId(), ct);
        await _audit.LogAsync("AddNote", "Order", id.ToString(), null, new { request.Note }, ct);
        return Ok(updated);
    }

    private Guid GetUserId()
    {
        var raw = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(raw, out var id)
            ? id
            : throw new UnauthorizedAccessException("Oturum geçersiz.");
    }
}
