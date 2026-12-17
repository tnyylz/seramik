using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Seramik.Application.Modules.Identity;
using Seramik.Domain.Modules.Audit;
using Seramik.Infrastructure.Persistence;

namespace Seramik.Infrastructure.Identity;

public sealed class UserAnonymizationService : IUserAnonymizationService
{
    private readonly AppDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly IConfiguration _configuration;

    public UserAnonymizationService(
        AppDbContext db,
        UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager,
        IConfiguration configuration)
    {
        _db = db;
        _userManager = userManager;
        _signInManager = signInManager;
        _configuration = configuration;
    }

    public async Task DeleteOwnAccountAsync(Guid userId, string password, string? remoteIp, CancellationToken ct = default)
    {
        var user = await _userManager.FindByIdAsync(userId.ToString())
            ?? throw new KeyNotFoundException("Kullanıcı bulunamadı.");

        if (!await _userManager.CheckPasswordAsync(user, password))
        {
            throw new InvalidOperationException("Mevcut parola hatalı.");
        }

        await AnonymizeUserAsync(userId, userId, remoteIp, ct);
        await _signInManager.SignOutAsync();
    }

    public async Task AnonymizeUserAsync(Guid targetUserId, Guid? actorUserId, string? remoteIp, CancellationToken ct = default)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == targetUserId, ct)
            ?? throw new KeyNotFoundException("Kullanıcı bulunamadı.");

        if (user.IsDeleted)
        {
            return;
        }

        var originalEmail = user.Email;
        var anonymizedEmail = $"deleted_{user.Id:N}@deleted.invalid";

        await using var tx = await _db.Database.BeginTransactionAsync(ct);

        // 1. Identity temel profil alanları
        user.FirstName = "KVKK";
        user.LastName = "ANONİM";
        user.Email = anonymizedEmail;
        user.NormalizedEmail = anonymizedEmail.ToUpperInvariant();
        user.UserName = anonymizedEmail;
        user.NormalizedUserName = anonymizedEmail.ToUpperInvariant();
        user.PhoneNumber = null;
        user.PhoneNumberConfirmed = false;
        user.AvatarStorageKey = null;
        user.PasswordHash = null;
        user.SecurityStamp = Guid.NewGuid().ToString("N");
        user.TwoFactorEnabled = false;
        user.LockoutEnabled = true;
        user.LockoutEnd = DateTimeOffset.MaxValue;
        user.IsDeleted = true;
        user.UpdatedAt = DateTimeOffset.UtcNow;

        // 2. Claims, Logins, Tokens tamamen silinir
        await _db.UserClaims.Where(c => c.UserId == targetUserId).ExecuteDeleteAsync(ct);
        await _db.UserLogins.Where(l => l.UserId == targetUserId).ExecuteDeleteAsync(ct);
        await _db.UserTokens.Where(t => t.UserId == targetUserId).ExecuteDeleteAsync(ct);

        // 3. Adresler ve stok bildirim abonelikleri tamamen silinir
        await _db.Addresses.IgnoreQueryFilters().Where(a => a.UserId == targetUserId).ExecuteDeleteAsync(ct);
        await _db.BackInStockSubscriptions.Where(s => s.UserId == targetUserId).ExecuteDeleteAsync(ct);

        // 4. EmailOutbox içeriği temizlenir
        if (!string.IsNullOrWhiteSpace(originalEmail))
        {
            await _db.EmailOutboxes
                .Where(e => e.ToAddress == originalEmail)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(e => e.ToAddress, "[ANONİMLEŞTİRİLDİ]")
                    .SetProperty(e => e.HtmlBody, "[ANONİMLEŞTİRİLDİ]")
                    .SetProperty(e => e.PlainTextBody, (string?)null)
                    .SetProperty(e => e.SensitivePayloadProtected, (string?)null), ct);
        }

        // 5. CustomOrder ekleri diskten silinir ve kayıt anonimleştirilir
        var attachments = await _db.CustomOrderAttachments
            .Where(a => a.CustomOrderRequest.UserId == targetUserId)
            .ToListAsync(ct);

        var storageRoot = _configuration["Storage:RootPath"];
        foreach (var att in attachments)
        {
            if (!string.IsNullOrWhiteSpace(storageRoot) && !string.IsNullOrWhiteSpace(att.StorageKey) && att.StorageKey != "[ANONİMLEŞTİRİLDİ]")
            {
                var safePath = Path.GetFullPath(Path.Combine(storageRoot, att.StorageKey.TrimStart('/')));
                if (safePath.StartsWith(Path.GetFullPath(storageRoot), StringComparison.OrdinalIgnoreCase) && File.Exists(safePath))
                {
                    File.Delete(safePath);
                }
            }
            att.StorageKey = "[ANONİMLEŞTİRİLDİ]";
            att.OriginalFileName = "[ANONİMLEŞTİRİLDİ]";
        }

        // 6. Review görünen adı anonimleştirilir
        await _db.Reviews.IgnoreQueryFilters()
            .Where(r => r.UserId == targetUserId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(r => r.DisplayName, "Anonim"), ct);

        // 7. Booking iletişim alanları maskelenir
        await _db.Bookings
            .Where(b => b.UserId == targetUserId)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(b => b.ContactName, "Anonim")
                .SetProperty(b => b.ContactEmail, "anonim@deleted.invalid")
                .SetProperty(b => b.ContactPhone, "0000000000"), ct);

        // 8. AuditLog IP ve JSON maskelenir
        await _db.AuditLogs
            .Where(a => a.ActorId == targetUserId)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(a => a.ActorEmail, anonymizedEmail)
                .SetProperty(a => a.IpAddress, "0.0.0.0")
                .SetProperty(a => a.OldValues, (string?)null)
                .SetProperty(a => a.NewValues, (string?)null), ct);

        // Not: ConsentRecord, Order ve Payment kayıtları yasal saklama nedeniyle korunur.

        _db.AuditLogs.Add(new AuditLog
        {
            ActorId = actorUserId,
            Action = "UserAnonymized",
            EntityType = nameof(ApplicationUser),
            EntityId = targetUserId.ToString(),
            IpAddress = "0.0.0.0"
        });

        await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }
}
