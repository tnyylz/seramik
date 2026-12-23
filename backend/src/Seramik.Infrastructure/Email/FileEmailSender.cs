using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Seramik.Application.Common.Interfaces;

namespace Seramik.Infrastructure.Email;

public sealed class FileEmailSender : IEmailSender
{
    private readonly string _outputDir;
    private readonly ILogger<FileEmailSender> _logger;

    public FileEmailSender(IConfiguration configuration, IHostEnvironment env, ILogger<FileEmailSender> logger)
    {
        _logger = logger;
        var configured = configuration["Email:FileOutputPath"];
        _outputDir = !string.IsNullOrWhiteSpace(configured)
            ? Path.GetFullPath(configured)
            : Path.GetFullPath(Path.Combine(env.ContentRootPath, "..", "..", "..", ".dev-mail"));

        Directory.CreateDirectory(_outputDir);
    }

    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
    {
        var safeTo = string.Concat(message.To.Select(c => char.IsLetterOrDigit(c) ? c : '_'));
        var fileName = $"{DateTime.UtcNow:yyyyMMdd_HHmmss_fff}_{safeTo}_{Guid.NewGuid():N}.html";
        var fullPath = Path.Combine(_outputDir, fileName);

        var content = $"""
            <!-- To: {message.To} | Subject: {message.Subject} | Locale: {message.Locale} -->
            <!DOCTYPE html>
            <html lang="{message.Locale}">
            <head><meta charset="utf-8" /><title>{System.Net.WebUtility.HtmlEncode(message.Subject)}</title></head>
            <body>
            {message.HtmlBody}
            </body>
            </html>
            """;

        await File.WriteAllTextAsync(fullPath, content, cancellationToken);
        if (!string.IsNullOrWhiteSpace(message.CalendarIcs))
        {
            var icsPath = Path.ChangeExtension(fullPath, ".ics");
            await File.WriteAllTextAsync(icsPath, message.CalendarIcs, cancellationToken);
        }
        _logger.LogInformation("Geliştirme e-postası dosyaya yazıldı: {FileName}", fileName);
    }
}
