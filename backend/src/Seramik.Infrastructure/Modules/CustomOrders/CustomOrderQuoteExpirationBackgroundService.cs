using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Seramik.Application.Modules.CustomOrders;

namespace Seramik.Infrastructure.Modules.CustomOrders;

public sealed class CustomOrderQuoteExpirationBackgroundService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<CustomOrderQuoteExpirationBackgroundService> _logger;

    public CustomOrderQuoteExpirationBackgroundService(
        IServiceScopeFactory scopeFactory,
        ILogger<CustomOrderQuoteExpirationBackgroundService> logger)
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
                var service = scope.ServiceProvider.GetRequiredService<ICustomOrderService>();
                var count = await service.ExpireOverdueQuotesAsync(stoppingToken);
                if (count > 0)
                {
                    _logger.LogInformation("{Count} adet süresi dolmuş özel sipariş teklifi Expired yapıldı.", count);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Özel sipariş teklif süresi kontrolü sırasında hata.");
            }

            await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken);
        }
    }
}
