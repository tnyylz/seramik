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

        var problemDetails = new ProblemDetails
        {
            Status = StatusCodes.Status500InternalServerError,
            Title = "Sunucu hatası",
            Detail = "İsteğiniz işlenirken beklenmedik bir hata oluştu. Lütfen tekrar deneyin.",
            Extensions =
            {
                ["traceId"] = httpContext.TraceIdentifier
            }
        };

        httpContext.Response.StatusCode = StatusCodes.Status500InternalServerError;
        await httpContext.Response.WriteAsJsonAsync(problemDetails, cancellationToken);
        return true;
    }
}
