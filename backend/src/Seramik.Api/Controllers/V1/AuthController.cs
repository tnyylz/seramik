using System.Security.Claims;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Seramik.Application.Modules.Cart;
using Seramik.Application.Modules.Identity;

namespace Seramik.Api.Controllers.V1;

[ApiController]
[Route("api/v1/auth")]
public sealed class AuthController : ControllerBase
{
    private readonly IAuthService _authService;
    private readonly IUserAnonymizationService _anonymizationService;
    private readonly ICartService _cartService;
    private readonly IAntiforgery _antiforgery;

    public AuthController(
        IAuthService authService,
        IUserAnonymizationService anonymizationService,
        ICartService cartService,
        IAntiforgery antiforgery)
    {
        _authService = authService;
        _anonymizationService = anonymizationService;
        _cartService = cartService;
        _antiforgery = antiforgery;
    }

    [HttpGet("csrf")]
    [AllowAnonymous]
    public IActionResult GetCsrfToken()
    {
        var tokens = _antiforgery.GetAndStoreTokens(HttpContext);
        return Ok(new { token = tokens.RequestToken });
    }

    [HttpGet("me")]
    [AllowAnonymous]
    public async Task<ActionResult<MeResponse>> Me(CancellationToken ct)
    {
        if (User.Identity?.IsAuthenticated != true)
        {
            return Ok(new MeResponse(false, null));
        }

        var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(userIdStr, out var userId))
        {
            return Ok(new MeResponse(false, null));
        }

        var user = await _authService.GetCurrentUserAsync(userId, ct);
        return user is null
            ? Ok(new MeResponse(false, null))
            : Ok(new MeResponse(true, user));
    }

    [HttpPost("register")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> Register([FromBody] RegisterRequest request, CancellationToken ct)
    {
        var remoteIp = HttpContext.Connection.RemoteIpAddress?.ToString();
        await _authService.RegisterAsync(request, remoteIp, ct);

        // Hesap enumeration'a karşı her durumda aynı genel mesaj
        return Ok(new
        {
            message = "Kayıt işleminiz alındı. E-posta adresinize doğrulama bağlantısı gönderildi."
        });
    }

    [HttpPost("confirm-email")]
    [AllowAnonymous]
    public async Task<IActionResult> ConfirmEmail([FromBody] ConfirmEmailRequest request, CancellationToken ct)
    {
        var ok = await _authService.ConfirmEmailAsync(request, ct);
        if (!ok)
        {
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "E-posta doğrulanamadı",
                Detail = "Doğrulama bağlantısı geçersiz veya süresi dolmuş."
            });
        }

        return Ok(new { message = "E-posta adresiniz başarıyla doğrulandı." });
    }

    [HttpPost("resend-confirmation")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> ResendConfirmation([FromBody] ResendConfirmationRequest request, CancellationToken ct)
    {
        await _authService.ResendConfirmationAsync(request, ct);
        return Ok(new
        {
            message = "Eğer hesabınız sistemde kayıtlıysa yeni doğrulama e-postası gönderildi."
        });
    }

    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<ActionResult<LoginResultDto>> Login([FromBody] LoginRequest request, CancellationToken ct)
    {
        var remoteIp = HttpContext.Connection.RemoteIpAddress?.ToString();
        var result = await _authService.LoginAsync(request, remoteIp, ct);

        if (result.IsLockedOut)
        {
            return StatusCode(StatusCodes.Status423Locked, new ProblemDetails
            {
                Status = StatusCodes.Status423Locked,
                Title = "Hesap kilitlendi",
                Detail = "Çok fazla başarısız giriş denemesi nedeniyle hesabınız geçici olarak kilitlendi."
            });
        }

        if (result.EmailNotConfirmed)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new ProblemDetails
            {
                Status = StatusCodes.Status403Forbidden,
                Title = "E-posta doğrulanmamış",
                Detail = "Giriş yapmadan önce e-posta adresinizi doğrulamanız gerekir.",
                Extensions = { ["code"] = "email_not_confirmed" }
            });
        }

        if (result.RequiresTwoFactor)
        {
            return Ok(result);
        }

        if (!result.Succeeded)
        {
            return Unauthorized(new ProblemDetails
            {
                Status = StatusCodes.Status401Unauthorized,
                Title = "Giriş başarısız",
                Detail = "E-posta veya parola hatalı."
            });
        }

        // Girişte misafir sepetini üye sepetiyle birleştir
        if (result.User is not null &&
            Request.Cookies.TryGetValue(CartController.GuestTokenCookieName, out var guestToken) &&
            !string.IsNullOrWhiteSpace(guestToken))
        {
            await _cartService.MergeGuestCartAsync(guestToken, result.User.Id, ct);
            Response.Cookies.Delete(CartController.GuestTokenCookieName);
        }

        return Ok(result);
    }

    [HttpPost("logout")]
    [Authorize]
    public async Task<IActionResult> Logout(CancellationToken ct)
    {
        var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        Guid? userId = Guid.TryParse(userIdStr, out var parsed) ? parsed : null;
        var email = User.FindFirstValue(ClaimTypes.Email);
        var remoteIp = HttpContext.Connection.RemoteIpAddress?.ToString();

        await _authService.LogoutAsync(userId, email, remoteIp, ct);
        return NoContent();
    }

    [HttpPost("forgot-password")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> ForgotPassword([FromBody] ForgotPasswordRequest request, CancellationToken ct)
    {
        await _authService.ForgotPasswordAsync(request, ct);
        return Ok(new
        {
            message = "Eğer bu e-posta adresi sistemde kayıtlıysa şifre sıfırlama bağlantısı gönderildi."
        });
    }

    [HttpPost("reset-password")]
    [AllowAnonymous]
    public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordRequest request, CancellationToken ct)
    {
        var ok = await _authService.ResetPasswordAsync(request, ct);
        if (!ok)
        {
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Şifre sıfırlanamadı",
                Detail = "Sıfırlama bağlantısı geçersiz veya süresi dolmuş."
            });
        }

        return Ok(new { message = "Şifreniz başarıyla güncellendi." });
    }

    [HttpPost("change-password")]
    [Authorize]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequest request, CancellationToken ct)
    {
        var userId = GetRequiredUserId();
        await _authService.ChangePasswordAsync(userId, request, ct);
        return NoContent();
    }

    [HttpGet("2fa/setup")]
    [Authorize]
    public async Task<ActionResult<TwoFactorSetupDto>> GetTwoFactorSetup(CancellationToken ct)
    {
        var userId = GetRequiredUserId();
        return Ok(await _authService.GetTwoFactorSetupAsync(userId, ct));
    }

    [HttpPost("2fa/enable")]
    [Authorize]
    public async Task<ActionResult<TwoFactorRecoveryCodesDto>> EnableTwoFactor(
        [FromBody] EnableTwoFactorRequest request,
        CancellationToken ct)
    {
        var userId = GetRequiredUserId();
        return Ok(await _authService.EnableTwoFactorAsync(userId, request, ct));
    }

    [HttpPost("2fa/disable")]
    [Authorize]
    public async Task<IActionResult> DisableTwoFactor(CancellationToken ct)
    {
        var userId = GetRequiredUserId();
        await _authService.DisableTwoFactorAsync(userId, ct);
        return NoContent();
    }

    [HttpPost("2fa/recovery-codes")]
    [Authorize]
    public async Task<ActionResult<TwoFactorRecoveryCodesDto>> RegenerateRecoveryCodes(CancellationToken ct)
    {
        var userId = GetRequiredUserId();
        return Ok(await _authService.RegenerateRecoveryCodesAsync(userId, ct));
    }

    [HttpPost("delete-account")]
    [Authorize]
    public async Task<IActionResult> DeleteOwnAccount([FromBody] DeleteAccountRequest request, CancellationToken ct)
    {
        var userId = GetRequiredUserId();
        var remoteIp = HttpContext.Connection.RemoteIpAddress?.ToString();
        await _anonymizationService.DeleteOwnAccountAsync(userId, request.Password, remoteIp, ct);
        return NoContent();
    }

    [HttpPost("/api/v1/admin/users/{userId:guid}/anonymize")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> AdminAnonymizeUser(Guid userId, CancellationToken ct)
    {
        var actorId = GetRequiredUserId();
        var remoteIp = HttpContext.Connection.RemoteIpAddress?.ToString();
        await _anonymizationService.AnonymizeUserAsync(userId, actorId, remoteIp, ct);
        return NoContent();
    }

    private Guid GetRequiredUserId()
    {
        var val = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(val, out var id)
            ? id
            : throw new UnauthorizedAccessException("Geçersiz oturum.");
    }
}
