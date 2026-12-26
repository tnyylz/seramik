using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Seramik.Application.Common.Interfaces;
using Seramik.Application.Modules.Admin;
using Seramik.Domain.Modules.Audit;

namespace Seramik.Api.Controllers.V1;

[ApiController]
[Route("api/v1/admin/settings")]
[Authorize(Roles = "Admin")]
public sealed class AdminSettingsController : ControllerBase
{
    private static readonly (string Key, string DefaultValue, string Description)[] DefaultSettings =
    [
        ("ReservationMinutes", "15", "Sepet/stok rezervasyon süresi (dakika)"),
        ("ShippingCost", "95.00", "Standart kargo ücreti (TRY)"),
        ("FreeShippingThreshold", "2500.00", "Ücretsiz kargo eşiği (TRY)"),
        ("SessionGenerationDays", "60", "Otomatik seans üretim gün sayısı"),
        ("AdminNotificationEmail", "atolye@topraksir.com", "Yönetici bildirim e-postası"),
        ("WhatsAppNumber", "+905551112233", "WhatsApp iletişim numarası")
    ];

    private readonly IAppDbContext _db;
    private readonly IAuditLogService _audit;

    public AdminSettingsController(IAppDbContext db, IAuditLogService audit)
    {
        _db = db;
        _audit = audit;
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<SiteSettingDto>>> GetAll(CancellationToken ct)
    {
        var existing = await _db.SiteSettings.AsNoTracking().ToListAsync(ct);
        var added = false;

        foreach (var (key, val, desc) in DefaultSettings)
        {
            if (existing.All(s => s.Key != key))
            {
                _db.SiteSettings.Add(new SiteSetting { Key = key, Value = val, Description = desc });
                added = true;
            }
        }

        if (added)
        {
            try
            {
                await _db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException)
            {
                // Eşzamanlı ilk istek aynı varsayılan anahtarları zaten eklemiş olabilir
            }
            existing = await _db.SiteSettings.AsNoTracking().ToListAsync(ct);
        }

        return Ok(existing.OrderBy(s => s.Key).Select(s => new SiteSettingDto(s.Key, s.Value, s.Description)).ToList());
    }

    [HttpPut]
    public async Task<ActionResult<IReadOnlyList<SiteSettingDto>>> UpdateAll(
        [FromBody] UpdateSiteSettingsRequest req,
        CancellationToken ct)
    {
        Guid? adminId = Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var uid) ? uid : null;
        var existing = await _db.SiteSettings.ToListAsync(ct);
        var beforeMap = existing.ToDictionary(s => s.Key, s => s.Value);

        foreach (var item in req.Settings)
        {
            var found = existing.FirstOrDefault(s => s.Key == item.Key);
            if (found is null)
            {
                found = new SiteSetting
                {
                    Key = item.Key.Trim(),
                    Value = item.Value.Trim(),
                    Description = item.Description,
                    UpdatedByAdminId = adminId
                };
                _db.SiteSettings.Add(found);
                existing.Add(found);
            }
            else
            {
                found.Value = item.Value.Trim();
                if (item.Description is not null) found.Description = item.Description;
                found.UpdatedByAdminId = adminId;
            }
        }

        await _db.SaveChangesAsync(ct);
        await _audit.LogAsync("UpdateSettings", "SiteSetting", "bulk", beforeMap, req.Settings, ct);

        return Ok(existing.OrderBy(s => s.Key).Select(s => new SiteSettingDto(s.Key, s.Value, s.Description)).ToList());
    }
}
