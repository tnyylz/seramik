using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Seramik.Application.Common.Interfaces;
using Seramik.Application.Modules.Catalog;
using Seramik.Application.Modules.GiftCards;
using Seramik.Domain.Modules.GiftCards;

namespace Seramik.Api.Controllers.V1;

[ApiController]
[Route("api/v1/admin/discounts")]
[Authorize(Roles = "Admin,Staff")]
public sealed class AdminDiscountsController : ControllerBase
{
    private readonly IAppDbContext _db;
    private readonly IAuditLogService _audit;

    public AdminDiscountsController(IAppDbContext db, IAuditLogService audit)
    {
        _db = db;
        _audit = audit;
    }

    [HttpGet]
    public async Task<ActionResult<PagedResult<AdminDiscountDto>>> List(
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var q = _db.DiscountCodes.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToUpperInvariant();
            q = q.Where(d => d.Code.Contains(term));
        }

        var total = await q.CountAsync(ct);
        var items = await q.OrderByDescending(d => d.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(d => new AdminDiscountDto(
                d.Id,
                d.Code,
                d.DiscountType,
                d.Value,
                d.Currency,
                d.MinOrderAmount,
                d.MaxUsageCount,
                d.UsageCount,
                d.ValidFrom,
                d.ValidUntil,
                d.IsActive,
                d.CreatedAt))
            .ToListAsync(ct);

        return Ok(new PagedResult<AdminDiscountDto>(items, total, page, pageSize));
    }

    [HttpPost]
    public async Task<ActionResult<object>> Create([FromBody] UpsertDiscountRequest req, CancellationToken ct)
    {
        var code = req.Code.Trim().ToUpperInvariant();
        if (await _db.DiscountCodes.AnyAsync(d => d.Code == code, ct))
        {
            return Conflict(new ProblemDetails { Status = 409, Title = "Kod mevcut", Detail = "Bu indirim kodu zaten tanımlı." });
        }

        var discount = new DiscountCode
        {
            Code = code,
            DiscountType = req.DiscountType,
            Value = req.Value,
            Currency = "TRY",
            MinOrderAmount = req.MinOrderAmount,
            MaxUsageCount = req.MaxUsageCount,
            ValidFrom = req.ValidFrom,
            ValidUntil = req.ValidUntil,
            IsActive = req.IsActive
        };

        _db.DiscountCodes.Add(discount);
        await _db.SaveChangesAsync(ct);
        await _audit.LogAsync("Create", "DiscountCode", discount.Id.ToString(), null, new { discount.Code, discount.Value, discount.DiscountType }, ct);
        return Created($"/api/v1/admin/discounts/{discount.Id}", new { discount.Id });
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpsertDiscountRequest req, CancellationToken ct)
    {
        var discount = await _db.DiscountCodes.FirstOrDefaultAsync(d => d.Id == id, ct);
        if (discount is null) return NotFound();

        discount.Code = req.Code.Trim().ToUpperInvariant();
        discount.DiscountType = req.DiscountType;
        discount.Value = req.Value;
        discount.MinOrderAmount = req.MinOrderAmount;
        discount.MaxUsageCount = req.MaxUsageCount;
        discount.ValidFrom = req.ValidFrom;
        discount.ValidUntil = req.ValidUntil;
        discount.IsActive = req.IsActive;

        await _db.SaveChangesAsync(ct);
        await _audit.LogAsync("Update", "DiscountCode", id.ToString(), null, new { discount.Code, discount.Value, discount.IsActive }, ct);
        return NoContent();
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var discount = await _db.DiscountCodes.FirstOrDefaultAsync(d => d.Id == id, ct);
        if (discount is null) return NotFound();
        discount.IsActive = false;
        await _db.SaveChangesAsync(ct);
        await _audit.LogAsync("Deactivate", "DiscountCode", id.ToString(), null, new { isActive = false }, ct);
        return NoContent();
    }
}
