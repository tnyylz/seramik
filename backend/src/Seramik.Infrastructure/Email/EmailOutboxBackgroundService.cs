using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Seramik.Application.Common.Interfaces;
using Seramik.Domain.Modules.Notifications;
using Seramik.Infrastructure.Persistence;

namespace Seramik.Infrastructure.Email;

public sealed class EmailOutboxBackgroundService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<EmailOutboxBackgroundService> _logger;

    public EmailOutboxBackgroundService(
        IServiceScopeFactory scopeFactory,
        ILogger<EmailOutboxBackgroundService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ProcessPendingAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "E-posta kuyruğu işlenirken hata oluştu.");
            }

            await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
        }
    }

    public async Task ProcessPendingAsync(CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var emailSender = scope.ServiceProvider.GetRequiredService<IEmailSender>();

        var now = DateTimeOffset.UtcNow;
        var pending = await db.EmailOutboxes
            .Where(e => e.Status == OutboxStatus.Pending &&
                        e.Attempts < 5 &&
                        (e.ScheduledAt == null || e.ScheduledAt <= now))
            .OrderBy(e => e.CreatedAt)
            .Take(20)
            .ToListAsync(ct);

        if (pending.Count == 0)
        {
            return;
        }

        foreach (var item in pending)
        {
            item.Attempts += 1;
            item.LastAttemptAt = now;

            try
            {
                await emailSender.SendAsync(
                    new EmailMessage(
                        item.ToAddress,
                        item.Subject,
                        item.HtmlBody,
                        item.PlainTextBody,
                        item.Locale,
                        item.CalendarIcs,
                        "randevu.ics"),
                    ct);

                item.Status = OutboxStatus.Sent;
                item.SentAt = DateTimeOffset.UtcNow;
                item.SensitivePayloadProtected = null; // Gönderim sonrası hassas veriyi temizle
            }
            catch (Exception ex)
            {
                item.LastError = ex.Message.Length > 1000 ? ex.Message[..1000] : ex.Message;
                if (item.Attempts >= 5)
                {
                    item.Status = OutboxStatus.Failed;
                }
            }
        }

        await db.SaveChangesAsync(ct);
    }
}
