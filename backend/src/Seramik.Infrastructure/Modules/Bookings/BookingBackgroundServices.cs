using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Seramik.Application.Modules.Bookings;

namespace Seramik.Infrastructure.Modules.Bookings;

public sealed class SessionGenerationBackgroundService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<SessionGenerationBackgroundService> _logger;

    public SessionGenerationBackgroundService(
        IServiceScopeFactory scopeFactory,
        ILogger<SessionGenerationBackgroundService> logger)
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
                using var scope = _scopeFactory.CreateScope();
                var service = scope.ServiceProvider.GetRequiredService<IBookingService>();
                var created = await service.GenerateUpcomingSessionsAsync(stoppingToken);
                if (created > 0)
                {
                    _logger.LogInformation("Otomatik seans üretimi tamamlandı: {Count} yeni seans oluşturuldu.", created);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Otomatik seans üretimi sırasında hata oluştu.");
            }

            await Task.Delay(TimeSpan.FromHours(6), stoppingToken);
        }
    }
}

public sealed class BookingMaintenanceBackgroundService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<BookingMaintenanceBackgroundService> _logger;

    public BookingMaintenanceBackgroundService(
        IServiceScopeFactory scopeFactory,
        ILogger<BookingMaintenanceBackgroundService> logger)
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
                using var scope = _scopeFactory.CreateScope();
                var service = scope.ServiceProvider.GetRequiredService<IBookingService>();
                var expired = await service.ExpirePendingBookingsAsync(stoppingToken);
                var reminded = await service.SendUpcomingRemindersAsync(stoppingToken);

                if (expired > 0 || reminded > 0)
                {
                    _logger.LogInformation("Randevu bakım döngüsü: {Expired} süresi dolan iptal, {Reminded} hatırlatma.", expired, reminded);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Randevu bakım servisi sırasında hata oluştu.");
            }

            await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken);
        }
    }
}
