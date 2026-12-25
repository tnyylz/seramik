using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Seramik.Application.Common.Interfaces;
using Seramik.Application.Modules.Admin;
using Seramik.Application.Modules.Catalog;
using Seramik.Application.Modules.Identity;
using Seramik.Infrastructure.Identity;
using Seramik.Infrastructure.Persistence;

namespace Seramik.Api.Controllers.V1;

[ApiController]
[Route("api/v1/admin/users")]
[Authorize(Roles = "Admin")]
public sealed class AdminUsersController : ControllerBase
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly RoleManager<ApplicationRole> _roleManager;
    private readonly IUserAnonymizationService _anonymizationService;
    private readonly IAuditLogService _audit;
    private readonly AppDbContext _db;

    public AdminUsersController(
        UserManager<ApplicationUser> userManager,
        RoleManager<ApplicationRole> roleManager,
        IUserAnonymizationService anonymizationService,
        IAuditLogService audit,
        AppDbContext db)
    {
        _userManager = userManager;
        _roleManager = roleManager;
        _anonymizationService = anonymizationService;
        _audit = audit;
        _db = db;
    }

    [HttpGet]
    public async Task<ActionResult<PagedResult<AdminUserListItemDto>>> List(
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var q = _userManager.Users.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            q = q.Where(u =>
                (u.Email != null && u.Email.ToLower().Contains(term)) ||
                u.FirstName.ToLower().Contains(term) ||
                u.LastName.ToLower().Contains(term));
        }

        var total = await q.CountAsync(ct);
        var users = await q.OrderByDescending(u => u.CreatedAt).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);

        var userIds = users.Select(u => u.Id).ToList();
        var rolesByUser = userIds.Count > 0
            ? await (from ur in _db.UserRoles.AsNoTracking()
                     join r in _db.Roles.AsNoTracking() on ur.RoleId equals r.Id
                     where userIds.Contains(ur.UserId)
                     select new { ur.UserId, RoleName = r.Name ?? string.Empty })
                    .ToListAsync(ct)
            : [];
        var roleLookup = rolesByUser
            .GroupBy(x => x.UserId)
            .ToDictionary(g => g.Key, g => g.Select(x => x.RoleName).ToList());

        var items = users.Select(u => new AdminUserListItemDto(
            u.Id,
            u.Email ?? "",
            u.FirstName,
            u.LastName,
            roleLookup.GetValueOrDefault(u.Id, []),
            u.EmailConfirmed,
            u.TwoFactorEnabled,
            u.LockoutEnd,
            u.IsDeleted,
            u.CreatedAt)).ToList();

        return Ok(new PagedResult<AdminUserListItemDto>(items, total, page, pageSize));
    }

    [HttpPost("{id:guid}/roles")]
    public async Task<IActionResult> UpdateRoles(Guid id, [FromBody] UpdateUserRolesRequest req, CancellationToken ct)
    {
        var user = await _userManager.FindByIdAsync(id.ToString());
        if (user is null) return NotFound();

        var allowed = new[] { "Admin", "Staff", "Customer" };
        var targetRoles = req.Roles.Where(r => allowed.Contains(r)).Distinct().ToList();
        if (targetRoles.Count == 0) targetRoles.Add("Customer");

        if (id == GetCurrentActorId() && !targetRoles.Contains("Admin"))
        {
            return BadRequest(new ProblemDetails
            {
                Status = 400,
                Title = "İşlem reddedildi",
                Detail = "Kendi Admin rolünüzü kaldıramazsınız."
            });
        }

        foreach (var role in targetRoles)
        {
            if (!await _roleManager.RoleExistsAsync(role))
            {
                await _roleManager.CreateAsync(new ApplicationRole { Name = role });
            }
        }

        var current = await _userManager.GetRolesAsync(user);
        await _userManager.RemoveFromRolesAsync(user, current);
        await _userManager.AddToRolesAsync(user, targetRoles);

        await _audit.LogAsync("UpdateRoles", "User", id.ToString(), new { roles = current }, new { roles = targetRoles }, ct);
        return NoContent();
    }

    [HttpPost("{id:guid}/lock")]
    public async Task<IActionResult> LockUser(Guid id, CancellationToken ct)
    {
        if (id == GetCurrentActorId())
        {
            return BadRequest(new ProblemDetails
            {
                Status = 400,
                Title = "İşlem reddedildi",
                Detail = "Kendi yönetici hesabınızı kilitleyemezsiniz."
            });
        }
        var user = await _userManager.FindByIdAsync(id.ToString());
        if (user is null) return NotFound();
        await _userManager.SetLockoutEnabledAsync(user, true);
        await _userManager.SetLockoutEndDateAsync(user, DateTimeOffset.UtcNow.AddYears(10));
        await _audit.LogAsync("Lock", "User", id.ToString(), null, new { locked = true }, ct);
        return NoContent();
    }

    [HttpPost("{id:guid}/unlock")]
    public async Task<IActionResult> UnlockUser(Guid id, CancellationToken ct)
    {
        var user = await _userManager.FindByIdAsync(id.ToString());
        if (user is null) return NotFound();
        await _userManager.SetLockoutEndDateAsync(user, null);
        await _userManager.ResetAccessFailedCountAsync(user);
        await _audit.LogAsync("Unlock", "User", id.ToString(), null, new { locked = false }, ct);
        return NoContent();
    }

    [HttpPost("{id:guid}/anonymize-verified")]
    public async Task<IActionResult> AnonymizeVerified(Guid id, [FromBody] AnonymizeUserVerifiedRequest req, CancellationToken ct)
    {
        var actorIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(actorIdStr, out var actorId)) return Unauthorized();

        if (id == actorId)
        {
            return BadRequest(new ProblemDetails
            {
                Status = 400,
                Title = "İşlem reddedildi",
                Detail = "Kendi yönetici hesabınızı anonimleştiremezsiniz."
            });
        }

        var admin = await _userManager.FindByIdAsync(actorIdStr);
        if (admin is null || !await _userManager.CheckPasswordAsync(admin, req.Password))
        {
            return BadRequest(new ProblemDetails
            {
                Status = 400,
                Title = "Parola doğrulaması başarısız",
                Detail = "KVKK anonimleştirme için kendi yönetici parolanızı doğru girmelisiniz."
            });
        }

        var remoteIp = HttpContext.Connection.RemoteIpAddress?.ToString();
        await _anonymizationService.AnonymizeUserAsync(id, actorId, remoteIp, ct);
        await _audit.LogAsync("AnonymizeUser", "User", id.ToString(), null, new { anonymized = true }, ct);
        return NoContent();
    }

    private Guid? GetCurrentActorId()
    {
        var val = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(val, out var id) ? id : null;
    }
}
