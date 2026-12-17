using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Seramik.Infrastructure.Identity;

namespace Seramik.Api.Filters;

/// <summary>
/// Admin ve Staff rollerindeki kullanıcılar 2FA kurmadan (TwoFactorEnabled = true)
/// /api/v1/auth dışındaki hiçbir endpoint'e erişemez (Production'da her zaman zorunlu;
/// Development'ta Auth:RequireAdminTwoFactor=false ile devre dışı bırakılabilir).
/// </summary>
public sealed class AdminTwoFactorRequirementFilter : IAsyncAuthorizationFilter
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IHostEnvironment _env;
    private readonly IConfiguration _configuration;

    public AdminTwoFactorRequirementFilter(
        UserManager<ApplicationUser> userManager,
        IHostEnvironment env,
        IConfiguration configuration)
    {
        _userManager = userManager;
        _env = env;
        _configuration = configuration;
    }

    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        var userPrincipal = context.HttpContext.User;
        if (userPrincipal.Identity?.IsAuthenticated != true)
        {
            return;
        }

        var isPrivileged = userPrincipal.IsInRole("Admin") || userPrincipal.IsInRole("Staff");
        if (!isPrivileged)
        {
            return;
        }

        var requireTwoFactor = !_env.IsDevelopment() || _configuration.GetValue("Auth:RequireAdminTwoFactor", true);
        if (!requireTwoFactor)
        {
            return;
        }

        var path = context.HttpContext.Request.Path.Value ?? string.Empty;
        if (path.StartsWith("/api/v1/auth", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var userId = userPrincipal.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return;
        }

        var user = await _userManager.FindByIdAsync(userId);
        if (user is not null && !user.TwoFactorEnabled)
        {
            context.Result = new ObjectResult(new ProblemDetails
            {
                Status = StatusCodes.Status403Forbidden,
                Title = "İki faktörlü doğrulama (2FA) gerekli",
                Detail = "Yönetici ve personel hesapları 2FA kurulumu tamamlanmadan bu işlemi yapamaz.",
                Extensions = { ["code"] = "2fa_setup_required" }
            })
            {
                StatusCode = StatusCodes.Status403Forbidden
            };
        }
    }
}
