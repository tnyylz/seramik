using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Seramik.Application.Common.Interfaces;
using Seramik.Application.Modules.Admin;
using Seramik.Application.Modules.Catalog;

namespace Seramik.Api.Controllers.V1;

[ApiController]
[Route("api/v1/admin/audit-logs")]
[Authorize(Roles = "Admin,Staff")]
public sealed class AdminAuditController : ControllerBase
{
    private readonly IAppDbContext _db;

    public AdminAuditController(IAppDbContext db)
    {
        _db = db;
    }

    [HttpGet]
    public async Task<ActionResult<PagedResult<AdminAuditLogDto>>> List(
        [FromQuery] string? actorEmail,
        [FromQuery] string? entityType,
        [FromQuery] string? action,
        [FromQuery] DateTimeOffset? from,
        [FromQuery] DateTimeOffset? to,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 25,
        CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var q = _db.AuditLogs.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(actorEmail))
        {
            var term = actorEmail.Trim().ToLowerInvariant();
            q = q.Where(a => a.ActorEmail != null && a.ActorEmail.ToLower().Contains(term));
        }

        if (!string.IsNullOrWhiteSpace(entityType))
        {
            var et = entityType.Trim().ToLowerInvariant();
            q = q.Where(a => a.EntityType.ToLower().Contains(et));
        }

        if (!string.IsNullOrWhiteSpace(action))
        {
            var act = action.Trim().ToLowerInvariant();
            q = q.Where(a => a.Action.ToLower().Contains(act));
        }

        if (from.HasValue) q = q.Where(a => a.CreatedAt >= from.Value);
        if (to.HasValue) q = q.Where(a => a.CreatedAt <= to.Value);

        var total = await q.CountAsync(ct);
        var items = await q
            .OrderByDescending(a => a.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(a => new AdminAuditLogDto(
                a.Id,
                a.ActorId,
                a.ActorEmail,
                a.Action,
                a.EntityType,
                a.EntityId,
                a.OldValues,
                a.NewValues,
                a.IpAddress,
                a.CreatedAt))
            .ToListAsync(ct);

        return Ok(new PagedResult<AdminAuditLogDto>(items, total, page, pageSize));
    }
}
