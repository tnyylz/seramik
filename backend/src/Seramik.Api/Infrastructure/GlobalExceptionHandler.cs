using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Seramik.Api.Infrastructure;

/// <summary>
/// İşlenmeyen tüm istisnaları yakalar.
/// İç detayları (stack trace, mesaj) loglar; kullanıcıya yalnızca genel bir hata döner.
/// Yığın izi ve iç mesajlar asla yanıtta gönderilmez — yalnızca logda bulunur.
/// </summary>
internal sealed class GlobalExceptionHandler : IExceptionHandler
{
    private readonly ILogger<GlobalExceptionHandler> _logger;

    public GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger)
    {
        _logger = logger;
    }

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        _logger.LogError(
            exception,
            "İşlenmeyen istisna yakalandı. TraceId: {TraceId} | Path: {Path} | Method: {Method}",
            httpContext.TraceIdentifier,
            httpContext.Request.Path.Value,
            httpContext.Request.Method);

        var (statusCode, title, detail) = exception switch
        {
            KeyNotFoundException => (StatusCodes.Status404NotFound, "Kayıt bulunamadı", exception.Message),
            InvalidOperationException => (StatusCodes.Status400BadRequest, "Geçersiz işlem", exception.Message),
            _ => (StatusCodes.Status500InternalServerError, "Sunucu hatası", "İsteğiniz işlenirken beklenmedik bir hata oluştu. Lütfen tekrar deneyin.")
        };

        var problemDetails = new ProblemDetails
        {
            Status = statusCode,
            Title = title,
            Detail = detail,
            Extensions =
            {
                ["traceId"] = httpContext.TraceIdentifier
            }
        };

        httpContext.Response.StatusCode = statusCode;
        await httpContext.Response.WriteAsJsonAsync(problemDetails, cancellationToken);
        return true;
    }
}
