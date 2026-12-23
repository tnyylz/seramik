using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Seramik.Application.Common.Interfaces;
using Seramik.Application.Modules.Admin;
using Seramik.Application.Modules.Bookings;
using Seramik.Application.Modules.Cart;
using Seramik.Application.Modules.CustomOrders;
using Seramik.Application.Modules.GiftCards;
using Seramik.Application.Modules.Identity;
using Seramik.Application.Modules.Orders;
using Seramik.Application.Modules.Payments;
using Seramik.Infrastructure.Caching;
using Seramik.Infrastructure.Email;
using Seramik.Infrastructure.Identity;
using Seramik.Infrastructure.Modules.Admin;
using Seramik.Infrastructure.Modules.Audit;
using Seramik.Infrastructure.Modules.Bookings;
using Seramik.Infrastructure.Modules.Cart;
using Seramik.Infrastructure.Modules.CustomOrders;
using Seramik.Infrastructure.Modules.GiftCards;
using Seramik.Infrastructure.Modules.Inventory;
using Seramik.Infrastructure.Modules.Orders;
using Seramik.Infrastructure.Modules.Payments;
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

        // Faz 4: Sepet, Sipariş, Adres ve Ödeme
        services.AddScoped<ICartService, CartService>();
        services.AddScoped<IAddressService, AddressService>();
        services.AddScoped<IOrderService, OrderService>();
        services.AddScoped<IPaymentGateway, IyzicoPaymentGateway>();
        services.AddScoped<IPaymentService, PaymentService>();
        services.AddHostedService<ReservationCleanupBackgroundService>();
        services.AddHostedService<PaymentReconciliationBackgroundService>();

        // E-posta (Email:Provider = File | Smtp)
        var emailProvider = configuration["Email:Provider"];
        if (string.Equals(emailProvider, "Smtp", StringComparison.OrdinalIgnoreCase))
        {
            services.AddScoped<IEmailSender, SmtpEmailSender>();
        }
        else
        {
            services.AddScoped<IEmailSender, FileEmailSender>();
        }
        services.AddHostedService<EmailOutboxBackgroundService>();

        // Caching & Storage
        services.AddMemoryCache();
        services.AddSingleton<ICacheService, MemoryCacheService>();
        services.AddScoped<IImageStorage, LocalImageStorage>();
        services.AddScoped<IPrivateFileStorage, LocalPrivateFileStorage>();

        // Faz 5: Kişiye Özel Sipariş
        services.AddSingleton<ICustomOrderStateMachine, CustomOrderStateMachine>();
        services.AddScoped<ICustomOrderService, CustomOrderService>();
        services.AddHostedService<CustomOrderQuoteExpirationBackgroundService>();

        // Faz 6: Randevu ve Etkinlik
        services.AddScoped<BookingService>();
        services.AddScoped<IBookingService>(sp => sp.GetRequiredService<BookingService>());
        services.AddScoped<IAdminBookingService>(sp => sp.GetRequiredService<BookingService>());
        services.AddHostedService<SessionGenerationBackgroundService>();
        services.AddHostedService<BookingMaintenanceBackgroundService>();

        // Faz 7a & 7b: Yönetim Paneli & Denetim
        services.AddHttpContextAccessor();
        services.AddScoped<IAuditLogService, AuditLogService>();
        services.AddScoped<IAdminDashboardService, AdminDashboardService>();
        services.AddScoped<IAdminOrderService, AdminOrderService>();
        services.AddScoped<IAdminPaymentService, AdminPaymentService>();

        // Faz 8a: Hediye Çeki & İndirim Kodu
        services.AddScoped<IGiftCardService, GiftCardService>();

        return services;
    }
}
