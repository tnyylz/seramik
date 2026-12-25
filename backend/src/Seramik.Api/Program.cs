using System.Net;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Serilog;
using Seramik.Api.Filters;
using Seramik.Api.Infrastructure;
using Seramik.Api.Middleware;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using System.Text.Json;
using System.Text.Json.Serialization;
using Seramik.Application;
using Seramik.Infrastructure;

// ─────────────────────────────────────────────────────────────────────────────
// Bootstrap logger — DI hazır olmadan uygulama başlamadan önce hataları yakalar
// ─────────────────────────────────────────────────────────────────────────────
Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Information()
    .WriteTo.Console()
    .CreateLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);

    // ─────────────────────────────────────────────────────────────────────────
    // Serilog — appsettings.json / appsettings.{Env}.json'dan yapılandırılır
    // ─────────────────────────────────────────────────────────────────────────
    builder.Host.UseSerilog((ctx, services, cfg) =>
        cfg.ReadFrom.Configuration(ctx.Configuration)
           .ReadFrom.Services(services)
           .Enrich.FromLogContext()
    );

    // ─────────────────────────────────────────────────────────────────────────
    // ProblemDetails — RFC 9457 uyumlu hata formatı
    // Tüm hata yanıtları tutarlı JSON yapısında döner
    // ─────────────────────────────────────────────────────────────────────────
    builder.Services.AddProblemDetails(opts =>
    {
        opts.CustomizeProblemDetails = ctx =>
        {
            ctx.ProblemDetails.Extensions["traceId"] = ctx.HttpContext.TraceIdentifier;
            // Production'da title/detail genel tutulur; ayrıntı yalnızca logda
        };
    });
    builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

    // ─────────────────────────────────────────────────────────────────────────
    // Health checks
    // TODO Phase 1: .AddNpgSql(connectionString) ile veritabanı kontrolü ekle
    // ─────────────────────────────────────────────────────────────────────────
    builder.Services.AddHealthChecks()
        .AddCheck<DatabaseHealthCheck>("postgresql");

    builder.Services.Configure<ForwardedHeadersOptions>(opts =>
    {
        opts.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
        opts.ForwardLimit = 1;
        var proxies = builder.Configuration.GetSection("Proxy:KnownProxies").Get<string[]>();
        if (proxies is not null)
        {
            foreach (var proxy in proxies)
            {
                if (IPAddress.TryParse(proxy, out var ip))
                {
                    opts.KnownProxies.Add(ip);
                }
            }
        }
    });

    // ─────────────────────────────────────────────────────────────────────────
    // CORS — izin verilen kaynaklar yapılandırmadan okunur (asla wildcard değil)
    // Development: http://localhost:3000 (appsettings.Development.json)
    // Production: gerçek alan adı (ortam değişkeni veya appsettings.Production.json)
    // ─────────────────────────────────────────────────────────────────────────
    var allowedOrigins = builder.Configuration
        .GetSection("Cors:AllowedOrigins")
        .Get<string[]>() ?? [];

    builder.Services.AddCors(opts =>
        opts.AddDefaultPolicy(policy =>
            policy.WithOrigins(allowedOrigins)
                  .AllowAnyMethod()
                  .AllowAnyHeader()
                  .AllowCredentials()
        )
    );

    // ─────────────────────────────────────────────────────────────────────────
    // Antiforgery — çift gönderim deseni (double-submit cookie pattern)
    // XSRF-TOKEN: JS tarafından okunabilir çerez (SameSite koruması ile)
    // X-XSRF-TOKEN: JS'nin gönderdiği başlık, sunucu doğrular
    // SameSite=Lax tek başına yeterli sayılmaz; antiforgery ek katman sağlar
    // ─────────────────────────────────────────────────────────────────────────
    builder.Services.AddAntiforgery(opts =>
    {
        opts.HeaderName = "X-XSRF-TOKEN";
        opts.Cookie.Name = "XSRF-TOKEN";
        opts.Cookie.HttpOnly = false;  // JS okuyabilmeli (çift gönderim deseni)
        opts.Cookie.SameSite = SameSiteMode.Strict;
        opts.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
            ? CookieSecurePolicy.SameAsRequest
            : CookieSecurePolicy.Always;
    });

    // Kimlik doğrulama / yetkilendirme (AddInfrastructure içinde Cookie Auth yapılandırılır)
    builder.Services.AddAuthorization();

    // Rate limiting — auth endpoint'leri için IP bazlı sınır
    builder.Services.AddRateLimiter(options =>
    {
        options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
        options.OnRejected = async (ctx, token) =>
        {
            ctx.HttpContext.Response.ContentType = "application/problem+json";
            await ctx.HttpContext.Response.WriteAsJsonAsync(new Microsoft.AspNetCore.Mvc.ProblemDetails
            {
                Status = StatusCodes.Status429TooManyRequests,
                Title = "Çok fazla istek",
                Detail = "Kısa süre içinde çok fazla deneme yaptınız. Lütfen biraz bekleyin."
            }, token);
        };

        options.AddPolicy("auth", httpContext =>
        {
            var cfg = httpContext.RequestServices.GetRequiredService<IConfiguration>();
            var limit = cfg.GetValue("Auth:RateLimitPermitCount", 10);
            var ip = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
            return RateLimitPartition.GetFixedWindowLimiter(
                partitionKey: $"auth:{ip}",
                factory: _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = limit,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0,
                    AutoReplenishment = true
                });
        });

        options.AddPolicy("commerce", httpContext =>
        {
            var cfg = httpContext.RequestServices.GetRequiredService<IConfiguration>();
            var limit = cfg.GetValue("Commerce:RateLimitPermitCount", 30);
            var ip = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
            return RateLimitPartition.GetFixedWindowLimiter(
                partitionKey: $"commerce:{ip}",
                factory: _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = limit,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0,
                    AutoReplenishment = true
                });
        });

        options.AddPolicy("reviews", httpContext =>
        {
            var cfg = httpContext.RequestServices.GetRequiredService<IConfiguration>();
            var limit = cfg.GetValue("Reviews:RateLimitPermitCount", 5);
            var userId = httpContext.User?.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            var ip = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
            return RateLimitPartition.GetFixedWindowLimiter(
                partitionKey: $"reviews:{userId ?? ip}",
                factory: _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = limit,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0,
                    AutoReplenishment = true
                });
        });
    });

    // ─────────────────────────────────────────────────────────────────────────
    // Controller — antiforgery, FluentValidation ve Admin 2FA filtreleri
    // ─────────────────────────────────────────────────────────────────────────
    builder.Services.AddControllers(opts =>
    {
        opts.Filters.Add<AntiforgeryValidationFilter>();
        opts.Filters.Add<FluentValidationFilter>();
        opts.Filters.Add<AdminTwoFactorRequirementFilter>();
    })
    .AddJsonOptions(opts =>
    {
        opts.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
        opts.JsonSerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
        opts.JsonSerializerOptions.Converters.Add(
            new JsonStringEnumConverter(JsonNamingPolicy.CamelCase));
    });

    // ─────────────────────────────────────────────────────────────────────────
    // Swagger / OpenAPI — yalnızca Development'ta etkin
    // ─────────────────────────────────────────────────────────────────────────
    builder.Services.AddEndpointsApiExplorer();
    builder.Services.AddSwaggerGen(opts =>
    {
        opts.SwaggerDoc("v1", new()
        {
            Title = "Seramik API",
            Version = "v1",
            Description = "Seramik e-ticaret ve randevu platformu API'si"
        });
    });

    // ─────────────────────────────────────────────────────────────────────────
    // Uygulama ve Altyapı servisleri
    // ─────────────────────────────────────────────────────────────────────────
    builder.Services.AddApplication();
    builder.Services.AddInfrastructure(builder.Configuration, builder.Environment);

    // ─────────────────────────────────────────────────────────────────────────
    // Storage:RootPath zorunlu doğrulama — eksikse uygulama başlamaz
    // ─────────────────────────────────────────────────────────────────────────
    var storageRoot = builder.Configuration["Storage:RootPath"];
    if (string.IsNullOrWhiteSpace(storageRoot))
    {
        throw new InvalidOperationException(
            "'Storage:RootPath' yapılandırması eksik. " +
            "Şu komutu çalıştırın: " +
            "dotnet user-secrets set \"Storage:RootPath\" \"C:\\Users\\tunay\\source\\repos\\seramik\\uploads\" " +
            "--project src/Seramik.Api/Seramik.Api.csproj");
    }

    try
    {
        Directory.CreateDirectory(storageRoot);
    }
    catch (Exception ex)
    {
        throw new InvalidOperationException(
            $"Storage dizini oluşturulamadı: '{storageRoot}'. Hata: {ex.Message}");
    }

    // ─────────────────────────────────────────────────────────────────────────
    var app = builder.Build();
    // ─────────────────────────────────────────────────────────────────────────

    // Güvenlik başlıkları — tüm API yanıtlarına eklenir (middleware zincirinin başında)
    app.UseForwardedHeaders();
    app.UseMiddleware<SecurityHeadersMiddleware>();

    app.UseExceptionHandler();
    app.UseStatusCodePages();

    if (app.Environment.IsDevelopment())
    {
        // Development: Swagger UI açık, HTTPS yönlendirme yok (proxy uyumluluğu için)
        app.UseSwagger();
        app.UseSwaggerUI(opts =>
        {
            opts.SwaggerEndpoint("/swagger/v1/swagger.json", "Seramik API v1");
            opts.RoutePrefix = "swagger";
        });

        // Veritabanı seed işlemi (Development)
        await Seramik.Infrastructure.Persistence.Seed.DataSeeder.SeedAsync(app.Services);
    }
    else
    {
        // Production: HTTPS zorunlu + HSTS
        app.UseHttpsRedirection();
        app.UseHsts();
    }

    // İstek loglama — /health çağrıları Verbose seviyesinde, diğerleri Information
    app.UseSerilogRequestLogging(opts =>
    {
        opts.GetLevel = (ctx, _, ex) =>
            ex is not null
                ? Serilog.Events.LogEventLevel.Error
                : ctx.Request.Path.StartsWithSegments("/health")
                    ? Serilog.Events.LogEventLevel.Verbose
                    : Serilog.Events.LogEventLevel.Information;

        opts.EnrichDiagnosticContext = (diag, ctx) =>
        {
            diag.Set("RemoteIp", ctx.Connection.RemoteIpAddress?.ToString());
            diag.Set("Host", ctx.Request.Host.Value);
            diag.Set("UserAgent", ctx.Request.Headers.UserAgent.ToString());
        };
    });

    app.UseCors();
    app.UseRateLimiter();
    app.UseAuthentication();
    app.UseAuthorization();

    // /media — statik dosya sunumu (yalnızca üretilen WebP varyantları, orijinaller servis edilmez)
    var mediaRoot = Path.GetFullPath(Path.Combine(storageRoot, "media"));
    Directory.CreateDirectory(mediaRoot);
    app.UseStaticFiles(new StaticFileOptions
    {
        FileProvider = new Microsoft.Extensions.FileProviders.PhysicalFileProvider(mediaRoot),
        RequestPath = "/media",
        ServeUnknownFileTypes = false,
        OnPrepareResponse = ctx =>
        {
            ctx.Context.Response.Headers.CacheControl = "public, max-age=31536000, immutable";
            ctx.Context.Response.Headers.XContentTypeOptions = "nosniff";
        }
    });

    app.MapControllers();

    // Sağlık kontrolü — detaylı JSON yanıt
    app.MapHealthChecks("/health", new HealthCheckOptions
    {
        ResponseWriter = async (ctx, report) =>
        {
            ctx.Response.ContentType = "application/json";
            var result = JsonSerializer.Serialize(new
            {
                status = report.Status.ToString(),
                timestamp = DateTime.UtcNow,
                environment = app.Environment.EnvironmentName,
                checks = report.Entries.Select(e => new
                {
                    name = e.Key,
                    status = e.Value.Status.ToString(),
                    description = e.Value.Description,
                    durationMs = Math.Round(e.Value.Duration.TotalMilliseconds, 2)
                })
            }, new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase
            });
            await ctx.Response.WriteAsync(result);
        }
    });

    await app.RunAsync();
}
catch (Exception ex) when (ex is not HostAbortedException)
{
    Log.Fatal(ex, "Uygulama beklenmedik şekilde sonlandı");
    throw;
}
finally
{
    await Log.CloseAndFlushAsync();
}

public partial class Program { }

internal sealed class DatabaseHealthCheck : IHealthCheck
{
    private readonly Seramik.Infrastructure.Persistence.AppDbContext _db;

    public DatabaseHealthCheck(Seramik.Infrastructure.Persistence.AppDbContext db)
    {
        _db = db;
    }

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var canConnect = await _db.Database.CanConnectAsync(cancellationToken);
            return canConnect
                ? HealthCheckResult.Healthy("PostgreSQL bağlantısı aktif.")
                : HealthCheckResult.Unhealthy("PostgreSQL bağlantısı kurulamadı.");
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy("PostgreSQL sağlık kontrolü başarısız.", ex);
        }
    }
}
