using System.Net;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Seramik.Application.Modules.Identity;
using Seramik.Domain.Modules.Audit;
using Seramik.Domain.Modules.Notifications;
using Seramik.Infrastructure.Persistence;

namespace Seramik.Infrastructure.Identity;

public sealed class AuthService : IAuthService
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly AppDbContext _db;
    private readonly IConfiguration _configuration;
    private readonly IHostEnvironment _env;

    public AuthService(
        UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager,
        AppDbContext db,
        IConfiguration configuration,
        IHostEnvironment env)
    {
        _userManager = userManager;
        _signInManager = signInManager;
        _db = db;
        _configuration = configuration;
        _env = env;
    }

    public async Task RegisterAsync(RegisterRequest request, string? remoteIp, CancellationToken ct = default)
    {
        var email = request.Email.Trim();
        var existing = await _userManager.FindByEmailAsync(email);
        if (existing is not null)
        {
            // Enumeration koruması: kullanıcı zaten varsa hata fırlatmadan çık
            return;
        }

        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            FirstName = request.FirstName.Trim(),
            LastName = request.LastName.Trim(),
            EmailConfirmed = false
        };

        var result = await _userManager.CreateAsync(user, request.Password);
        if (!result.Succeeded)
        {
            var msg = string.Join(" ", result.Errors.Select(e => e.Description));
            throw new InvalidOperationException(msg);
        }

        await _userManager.AddToRoleAsync(user, "Customer");

        var token = await _userManager.GenerateEmailConfirmationTokenAsync(user);
        await EnqueueConfirmationEmailAsync(user, token, request.Locale, ct);

        _db.AuditLogs.Add(new AuditLog
        {
            ActorId = user.Id,
            ActorEmail = user.Email,
            Action = "Register",
            EntityType = nameof(ApplicationUser),
            EntityId = user.Id.ToString(),
            IpAddress = remoteIp
        });
        await _db.SaveChangesAsync(ct);
    }

    public async Task<bool> ConfirmEmailAsync(ConfirmEmailRequest request, CancellationToken ct = default)
    {
        if (!Guid.TryParse(request.UserId, out _))
        {
            return false;
        }

        var user = await _userManager.FindByIdAsync(request.UserId);
        if (user is null || user.IsDeleted)
        {
            return false;
        }

        var result = await _userManager.ConfirmEmailAsync(user, request.Token);
        return result.Succeeded;
    }

    public async Task ResendConfirmationAsync(ResendConfirmationRequest request, CancellationToken ct = default)
    {
        var user = await _userManager.FindByEmailAsync(request.Email.Trim());
        if (user is null || user.IsDeleted || user.EmailConfirmed)
        {
            // Enumeration koruması
            return;
        }

        var token = await _userManager.GenerateEmailConfirmationTokenAsync(user);
        await EnqueueConfirmationEmailAsync(user, token, request.Locale, ct);
        await _db.SaveChangesAsync(ct);
    }

    public async Task<LoginResultDto> LoginAsync(LoginRequest request, string? remoteIp, CancellationToken ct = default)
    {
        var email = request.Email.Trim();
        var user = await _userManager.FindByEmailAsync(email);

        if (user is null || user.IsDeleted)
        {
            await WriteAuthAuditAsync(null, email, "LoginFailed", remoteIp, ct);
            return new LoginResultDto(false, false, false, false, false, null);
        }

        if (!user.EmailConfirmed)
        {
            await WriteAuthAuditAsync(user.Id, user.Email, "LoginFailedEmailUnconfirmed", remoteIp, ct);
            return new LoginResultDto(false, false, false, false, true, null);
        }

        var signInCheck = await _signInManager.CheckPasswordSignInAsync(user, request.Password, lockoutOnFailure: true);
        if (signInCheck.IsLockedOut)
        {
            await WriteAuthAuditAsync(user.Id, user.Email, "LoginLockedOut", remoteIp, ct);
            return new LoginResultDto(false, false, false, true, false, null);
        }

        if (!signInCheck.Succeeded)
        {
            await WriteAuthAuditAsync(user.Id, user.Email, "LoginFailed", remoteIp, ct);
            return new LoginResultDto(false, false, false, false, false, null);
        }

        if (user.TwoFactorEnabled)
        {
            var verified = false;
            if (!string.IsNullOrWhiteSpace(request.TwoFactorCode))
            {
                var cleanCode = request.TwoFactorCode.Replace(" ", string.Empty).Replace("-", string.Empty);
                verified = await _userManager.VerifyTwoFactorTokenAsync(
                    user,
                    _userManager.Options.Tokens.AuthenticatorTokenProvider,
                    cleanCode)
                    || await _userManager.VerifyTwoFactorTokenAsync(
                        user,
                        TokenOptions.DefaultEmailProvider,
                        cleanCode);
            }
            else if (!string.IsNullOrWhiteSpace(request.RecoveryCode))
            {
                var redeem = await _userManager.RedeemTwoFactorRecoveryCodeAsync(
                    user,
                    request.RecoveryCode.Replace(" ", string.Empty));
                verified = redeem.Succeeded;
            }
            else
            {
                // Kod henüz girilmediyse e-posta ile 6 haneli 2FA doğrulama kodu gönder
                var emailCode = await _userManager.GenerateTwoFactorTokenAsync(user, TokenOptions.DefaultEmailProvider);
                _db.EmailOutboxes.Add(new EmailOutbox
                {
                    ToAddress = user.Email!,
                    Subject = "Giriş Doğrulama Kodunuz — Toprak & Sır",
                    HtmlBody = $"<p>Merhaba {WebUtility.HtmlEncode(user.FirstName)},</p>" +
                               $"<p>Giriş doğrulama kodunuz: <strong style=\"font-size:20px;letter-spacing:3px;\">{WebUtility.HtmlEncode(emailCode)}</strong></p>",
                    PlainTextBody = $"Giriş doğrulama kodunuz: {emailCode}",
                    Locale = "tr",
                    Status = OutboxStatus.Pending
                });
                await _db.SaveChangesAsync(ct);
            }

            if (!verified)
            {
                if (!string.IsNullOrWhiteSpace(request.TwoFactorCode) || !string.IsNullOrWhiteSpace(request.RecoveryCode))
                {
                    await WriteAuthAuditAsync(user.Id, user.Email, "LoginTwoFactorFailed", remoteIp, ct);
                }
                return new LoginResultDto(false, true, false, false, false, null);
            }
        }

        // Oturum yenileme & security stamp güncelleme
        await _userManager.UpdateSecurityStampAsync(user);
        await _signInManager.SignInAsync(user, isPersistent: request.RememberMe);

        await WriteAuthAuditAsync(user.Id, user.Email, "LoginSuccess", remoteIp, ct);

        var info = await BuildUserInfoAsync(user);
        return new LoginResultDto(true, false, info.RequiresTwoFactorSetup, false, false, info);
    }

    public async Task LogoutAsync(Guid? userId, string? email, string? remoteIp, CancellationToken ct = default)
    {
        await _signInManager.SignOutAsync();
        await WriteAuthAuditAsync(userId, email, "Logout", remoteIp, ct);
    }

    public async Task<UserInfoDto?> GetCurrentUserAsync(Guid userId, CancellationToken ct = default)
    {
        var user = await _userManager.FindByIdAsync(userId.ToString());
        if (user is null || user.IsDeleted)
        {
            return null;
        }

        return await BuildUserInfoAsync(user);
    }

    public async Task ForgotPasswordAsync(ForgotPasswordRequest request, CancellationToken ct = default)
    {
        var user = await _userManager.FindByEmailAsync(request.Email.Trim());
        if (user is null || user.IsDeleted || !user.EmailConfirmed)
        {
            // Enumeration koruması: her zaman aynı yanıt
            return;
        }

        var token = await _userManager.GeneratePasswordResetTokenAsync(user);
        var locale = request.Locale == "en" ? "en" : "tr";
        var baseUrl = GetFrontendBaseUrl();
        var encodedEmail = WebUtility.UrlEncode(user.Email!);
        var encodedToken = WebUtility.UrlEncode(token);
        var resetUrl = $"{baseUrl}/{locale}/sifre-sifirla?email={encodedEmail}&token={encodedToken}";

        var (subject, body) = locale == "en"
            ? ("Reset your password — Toprak & Sır",
               $"<p>Hello {WebUtility.HtmlEncode(user.FirstName)},</p><p>Click the link below to reset your password:</p><p><a href=\"{resetUrl}\">Reset Password</a></p>")
            : ("Şifre sıfırlama talebi — Toprak & Sır",
               $"<p>Merhaba {WebUtility.HtmlEncode(user.FirstName)},</p><p>Şifrenizi sıfırlamak için aşağıdaki bağlantıya tıklayın:</p><p><a href=\"{resetUrl}\">Şifremi Sıfırla</a></p>");

        _db.EmailOutboxes.Add(new EmailOutbox
        {
            ToAddress = user.Email!,
            Subject = subject,
            HtmlBody = body,
            PlainTextBody = resetUrl,
            Locale = locale,
            Status = OutboxStatus.Pending
        });

        await _db.SaveChangesAsync(ct);
    }

    public async Task<bool> ResetPasswordAsync(ResetPasswordRequest request, CancellationToken ct = default)
    {
        var user = await _userManager.FindByEmailAsync(request.Email.Trim());
        if (user is null || user.IsDeleted)
        {
            return false;
        }

        var result = await _userManager.ResetPasswordAsync(user, request.Token, request.NewPassword);
        if (!result.Succeeded)
        {
            return false;
        }

        await _userManager.UpdateSecurityStampAsync(user);
        return true;
    }

    public async Task ChangePasswordAsync(Guid userId, ChangePasswordRequest request, CancellationToken ct = default)
    {
        var user = await _userManager.FindByIdAsync(userId.ToString())
            ?? throw new KeyNotFoundException("Kullanıcı bulunamadı.");

        var result = await _userManager.ChangePasswordAsync(user, request.CurrentPassword, request.NewPassword);
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(string.Join(" ", result.Errors.Select(e => e.Description)));
        }

        await _userManager.UpdateSecurityStampAsync(user);
        await _signInManager.RefreshSignInAsync(user);
    }

    public async Task<TwoFactorSetupDto> GetTwoFactorSetupAsync(Guid userId, CancellationToken ct = default)
    {
        var user = await _userManager.FindByIdAsync(userId.ToString())
            ?? throw new KeyNotFoundException("Kullanıcı bulunamadı.");

        var key = await _userManager.GetAuthenticatorKeyAsync(user);
        if (string.IsNullOrEmpty(key))
        {
            await _userManager.ResetAuthenticatorKeyAsync(user);
            key = await _userManager.GetAuthenticatorKeyAsync(user);
        }

        var issuer = UrlEncoder.Default.Encode("ToprakVeSir");
        var email = UrlEncoder.Default.Encode(user.Email ?? user.UserName ?? user.Id.ToString());
        var uri = $"otpauth://totp/{issuer}:{email}?secret={key}&issuer={issuer}&digits=6";

        return new TwoFactorSetupDto(key!, uri, user.TwoFactorEnabled);
    }

    public async Task<TwoFactorRecoveryCodesDto> EnableTwoFactorAsync(Guid userId, EnableTwoFactorRequest request, CancellationToken ct = default)
    {
        var user = await _userManager.FindByIdAsync(userId.ToString())
            ?? throw new KeyNotFoundException("Kullanıcı bulunamadı.");

        var code = request.Code.Replace(" ", string.Empty).Replace("-", string.Empty);
        var isValid = await _userManager.VerifyTwoFactorTokenAsync(
            user,
            _userManager.Options.Tokens.AuthenticatorTokenProvider,
            code);

        if (!isValid)
        {
            throw new InvalidOperationException("Doğrulama kodu geçersiz.");
        }

        await _userManager.SetTwoFactorEnabledAsync(user, true);
        await _userManager.UpdateSecurityStampAsync(user);
        await _signInManager.RefreshSignInAsync(user);

        var recoveryCodes = await _userManager.GenerateNewTwoFactorRecoveryCodesAsync(user, 8)
            ?? Array.Empty<string>();

        return new TwoFactorRecoveryCodesDto(recoveryCodes.ToList());
    }

    public async Task DisableTwoFactorAsync(Guid userId, CancellationToken ct = default)
    {
        var user = await _userManager.FindByIdAsync(userId.ToString())
            ?? throw new KeyNotFoundException("Kullanıcı bulunamadı.");

        var roles = await _userManager.GetRolesAsync(user);
        if (IsAdminTwoFactorRequired() && roles.Any(r => r is "Admin" or "Staff"))
        {
            throw new InvalidOperationException("Yönetici ve personel hesaplarında 2FA kapatılamaz.");
        }

        await _userManager.SetTwoFactorEnabledAsync(user, false);
        await _userManager.ResetAuthenticatorKeyAsync(user);
        await _signInManager.RefreshSignInAsync(user);
    }

    public async Task<TwoFactorRecoveryCodesDto> RegenerateRecoveryCodesAsync(Guid userId, CancellationToken ct = default)
    {
        var user = await _userManager.FindByIdAsync(userId.ToString())
            ?? throw new KeyNotFoundException("Kullanıcı bulunamadı.");

        if (!user.TwoFactorEnabled)
        {
            throw new InvalidOperationException("Önce iki faktörlü doğrulamayı etkinleştirin.");
        }

        var codes = await _userManager.GenerateNewTwoFactorRecoveryCodesAsync(user, 8)
            ?? Array.Empty<string>();

        return new TwoFactorRecoveryCodesDto(codes.ToList());
    }

    public bool IsAdminTwoFactorRequired()
    {
        if (!_env.IsDevelopment())
        {
            return true;
        }

        return _configuration.GetValue("Auth:RequireAdminTwoFactor", true);
    }

    private async Task<UserInfoDto> BuildUserInfoAsync(ApplicationUser user)
    {
        var roles = (await _userManager.GetRolesAsync(user)).ToList();
        var requiresSetup = IsAdminTwoFactorRequired() &&
                            roles.Any(r => r is "Admin" or "Staff") &&
                            !user.TwoFactorEnabled;

        return new UserInfoDto(
            user.Id,
            user.Email ?? string.Empty,
            user.FirstName ?? string.Empty,
            user.LastName ?? string.Empty,
            roles,
            user.TwoFactorEnabled,
            requiresSetup);
    }

    private async Task EnqueueConfirmationEmailAsync(
        ApplicationUser user,
        string token,
        string locale,
        CancellationToken ct)
    {
        var loc = locale == "en" ? "en" : "tr";
        var baseUrl = GetFrontendBaseUrl();
        var confirmUrl = $"{baseUrl}/{loc}/eposta-onay?userId={user.Id}&token={WebUtility.UrlEncode(token)}";

        var (subject, body) = loc == "en"
            ? ("Confirm your email — Toprak & Sır",
               $"<p>Hello {WebUtility.HtmlEncode(user.FirstName)},</p><p>Please confirm your email address:</p><p><a href=\"{confirmUrl}\">Confirm Email</a></p>")
            : ("E-posta adresinizi doğrulayın — Toprak & Sır",
               $"<p>Merhaba {WebUtility.HtmlEncode(user.FirstName)},</p><p>Hesabınızı aktifleştirmek için aşağıdaki bağlantıya tıklayın:</p><p><a href=\"{confirmUrl}\">E-postamı Doğrula</a></p>");

        _db.EmailOutboxes.Add(new EmailOutbox
        {
            ToAddress = user.Email!,
            Subject = subject,
            HtmlBody = body,
            PlainTextBody = confirmUrl,
            Locale = loc,
            Status = OutboxStatus.Pending
        });

        await Task.CompletedTask;
    }

    private string GetFrontendBaseUrl()
    {
        var configured = _configuration["Frontend:BaseUrl"]
            ?? _configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()?.FirstOrDefault()
            ?? "http://localhost:3000";
        return configured.TrimEnd('/');
    }

    private async Task WriteAuthAuditAsync(Guid? userId, string? email, string action, string? remoteIp, CancellationToken ct)
    {
        _db.AuditLogs.Add(new AuditLog
        {
            ActorId = userId,
            ActorEmail = email,
            Action = action,
            EntityType = nameof(ApplicationUser),
            EntityId = userId?.ToString() ?? "anonymous",
            IpAddress = remoteIp
        });
        await _db.SaveChangesAsync(ct);
    }
}
