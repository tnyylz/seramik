namespace Seramik.Api.Middleware;

/// <summary>
/// Tüm API yanıtlarına güvenlik başlıkları ekler.
/// CSP Phase 0'da Report-Only modunda başlar; Phase 9'da zorunlu hale getirilecek.
/// Not: Sayfa düzeyindeki CSP Next.js headers() yapılandırmasında yönetilir.
/// </summary>
public sealed class SecurityHeadersMiddleware
{
    private readonly RequestDelegate _next;

    public SecurityHeadersMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var headers = context.Response.Headers;

        // İçerik türü koklama saldırılarına karşı
        headers["X-Content-Type-Options"] = "nosniff";

        // Clickjacking saldırılarına karşı
        headers["X-Frame-Options"] = "DENY";

        // Referrer bilgisi sızdırma kontrolü
        headers["Referrer-Policy"] = "strict-origin-when-cross-origin";

        // Gereksiz tarayıcı API'lerine erişimi kısıtla
        headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=(), payment=()";

        // Zorunlu CSP (Phase 9)
        headers["Content-Security-Policy"] =
            "default-src 'self'; " +
            "script-src 'self'; " +
            "style-src 'self' 'unsafe-inline'; " +
            "img-src 'self' data: blob:; " +
            "font-src 'self'; " +
            "connect-src 'self'; " +
            "frame-ancestors 'none';";

        if (context.Request.IsHttps)
        {
            headers["Strict-Transport-Security"] = "max-age=31536000; includeSubDomains";
        }

        // Sunucu bilgisi açıklamasını engelle
        headers.Remove("Server");
        headers.Remove("X-Powered-By");

        await _next(context);
    }
}
