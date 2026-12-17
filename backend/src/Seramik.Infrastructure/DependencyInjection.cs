using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Seramik.Application.Common.Interfaces;
using Seramik.Application.Modules.Identity;
using Seramik.Infrastructure.Caching;
using Seramik.Infrastructure.Email;
using Seramik.Infrastructure.Identity;
using Seramik.Infrastructure.Persistence;
using Seramik.Infrastructure.Storage;

namespace Seramik.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment? environment = null)
    {
        var connectionString = configuration.GetConnectionString("Default");

        services.AddDbContext<AppDbContext>(options =>
        {
            options.UseNpgsql(connectionString, npgsqlOptions =>
            {
                npgsqlOptions.MigrationsAssembly(typeof(AppDbContext).Assembly.FullName);
            });
            options.UseSnakeCaseNamingConvention();
        });

        services.AddScoped<IAppDbContext>(provider => provider.GetRequiredService<AppDbContext>());

        // Identity + Cookie Authentication (JWT YOK)
        services.AddIdentityCore<ApplicationUser>(options =>
        {
            options.Password.RequireDigit = true;
            options.Password.RequireLowercase = true;
            options.Password.RequireUppercase = true;
            options.Password.RequireNonAlphanumeric = true;
            options.Password.RequiredLength = 8;

            options.Lockout.AllowedForNewUsers = true;
            options.Lockout.MaxFailedAccessAttempts = 5;
            options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);

            options.SignIn.RequireConfirmedEmail = true;
            options.User.RequireUniqueEmail = true;
        })
        .AddRoles<ApplicationRole>()
        .AddSignInManager()
        .AddEntityFrameworkStores<AppDbContext>()
        .AddDefaultTokenProviders();

        services.Configure<SecurityStampValidatorOptions>(options =>
        {
            options.ValidationInterval = TimeSpan.FromMinutes(1);
        });

        var isDevelopment = environment?.IsDevelopment() ?? false;

        services.AddAuthentication(options =>
        {
            options.DefaultScheme = IdentityConstants.ApplicationScheme;
            options.DefaultAuthenticateScheme = IdentityConstants.ApplicationScheme;
            options.DefaultChallengeScheme = IdentityConstants.ApplicationScheme;
            options.DefaultSignInScheme = IdentityConstants.ApplicationScheme;
        })
        .AddIdentityCookies(options =>
        {
            options.ApplicationCookie?.Configure(cookie =>
            {
                cookie.Cookie.Name = "seramik.auth";
                cookie.Cookie.HttpOnly = true;
                cookie.Cookie.SameSite = SameSiteMode.Lax;
                cookie.Cookie.SecurePolicy = isDevelopment
                    ? CookieSecurePolicy.SameAsRequest
                    : CookieSecurePolicy.Always;

                cookie.SlidingExpiration = true;
                cookie.ExpireTimeSpan = TimeSpan.FromDays(14);

                cookie.Events = new CookieAuthenticationEvents
                {
                    OnSigningIn = ctx =>
                    {
                        var isPrivileged = ctx.Principal?.Claims.Any(c =>
                            c.Type == ClaimTypes.Role && (c.Value == "Admin" || c.Value == "Staff")) == true;

                        if (isPrivileged)
                        {
                            // Admin/Staff için kısa boşta kalma süresi (30 dk)
                            ctx.Properties.ExpiresUtc = DateTimeOffset.UtcNow.AddMinutes(30);
                        }
                        return Task.CompletedTask;
                    },
                    OnRedirectToLogin = ctx =>
                    {
                        ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
                        return Task.CompletedTask;
                    },
                    OnRedirectToAccessDenied = ctx =>
                    {
                        ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
                        return Task.CompletedTask;
                    }
                };
            });
        });

        // Auth & KVKK Servisleri
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IUserAnonymizationService, UserAnonymizationService>();

        // E-posta
        services.AddScoped<IEmailSender, FileEmailSender>();
        services.AddHostedService<EmailOutboxBackgroundService>();

        // Caching & Storage
        services.AddMemoryCache();
        services.AddSingleton<ICacheService, MemoryCacheService>();
        services.AddScoped<IImageStorage, LocalImageStorage>();

        return services;
    }
}
