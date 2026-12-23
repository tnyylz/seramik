using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Seramik.Domain.Modules.Inventory;
using Seramik.Infrastructure.Persistence;

namespace Seramik.Infrastructure.Modules.Inventory;

public sealed class ReservationCleanupBackgroundService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<ReservationCleanupBackgroundService> _logger;

    public ReservationCleanupBackgroundService(
        IServiceScopeFactory scopeFactory,
        ILogger<ReservationCleanupBackgroundService> logger)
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
                await CleanupExpiredAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Rezervasyon süre dolumu temizliği sırasında hata oluştu.");
            }

            await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken);
        }
    }

    public async Task CleanupExpiredAsync(CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var now = DateTimeOffset.UtcNow;

        var expired = await db.StockReservations
            .Where(r => r.Status == StockReservationStatus.Active && r.ExpiresAt < now)
            .Take(100)
            .ToListAsync(ct);

        if (expired.Count > 0)
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            foreach (var res in expired)
            {
                res.Status = StockReservationStatus.Expired;
                await db.Database.ExecuteSqlInterpolatedAsync(
                    $"UPDATE stock_items SET quantity_reserved = GREATEST(0, quantity_reserved - {res.Quantity}), updated_at = {now} WHERE id = {res.StockItemId}",
                    ct);

                db.StockMovements.Add(new StockMovement
                {
                    StockItemId = res.StockItemId,
                    MovementType = StockMovementType.Released,
                    Quantity = res.Quantity,
                    ReferenceId = res.OrderId ?? res.CartId,
                    ReferenceType = "ReservationExpired",
                    Note = "Arka plan servisi tarafından süresi dolan rezervasyon serbest bırakıldı"
                });
            }

            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }

        // Terk edilmiş süresi dolmuş misafir sepetlerini temizle
        await db.Carts
            .Where(c => c.UserId == null && c.ExpiresAt < now)
            .ExecuteDeleteAsync(ct);
    }
}
