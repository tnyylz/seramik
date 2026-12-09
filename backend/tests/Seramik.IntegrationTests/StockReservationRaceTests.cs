using Microsoft.EntityFrameworkCore;
using Seramik.Domain.Modules.Inventory;
using Shouldly;
using Xunit;

namespace Seramik.IntegrationTests;

public class StockReservationRaceTests
{
    [Fact]
    public async Task StockItem_ConcurrentUpdates_ThrowsDbUpdateConcurrencyException()
    {
        // Arrange
        await using var initContext = TestDatabaseFixture.CreateContext();
        var stockItem = new StockItem
        {
            QuantityOnHand = 1, // Tekil el yapımı ürün (yalnızca 1 adet stok)
            QuantityReserved = 0
        };
        initContext.StockItems.Add(stockItem);
        await initContext.SaveChangesAsync();

        // İki farklı DbContext (aynı anda iki farklı HTTP isteği simülasyonu)
        await using var client1Context = TestDatabaseFixture.CreateContext();
        await using var client2Context = TestDatabaseFixture.CreateContext();

        var item1 = await client1Context.StockItems.FindAsync(stockItem.Id);
        var item2 = await client2Context.StockItems.FindAsync(stockItem.Id);

        item1.ShouldNotBeNull();
        item2.ShouldNotBeNull();

        // Act & Assert
        // İstemci 1 stoku rezerve eder ve kaydeder
        item1.QuantityReserved = 1;
        await client1Context.SaveChangesAsync();

        // İstemci 2 eski veriye dayanarak rezervasyon yapmaya çalışır
        item2.QuantityReserved = 1;

        // xmin concurrency token sayesinde istemci 2'nin güncellemesi çakışma hatası fırlatmalıdır
        var exception = await Should.ThrowAsync<DbUpdateConcurrencyException>(async () =>
        {
            await client2Context.SaveChangesAsync();
        });

        exception.ShouldNotBeNull();

        // Temizlik
        await using var cleanupContext = TestDatabaseFixture.CreateContext();
        var itemToClean = await cleanupContext.StockItems.FindAsync(stockItem.Id);
        if (itemToClean is not null)
        {
            cleanupContext.StockItems.Remove(itemToClean);
            await cleanupContext.SaveChangesAsync();
        }
    }

    [Fact]
    public async Task StockItem_ExceedingAvailableStock_ViolatesCheckConstraint()
    {
        // Arrange
        await using var context = TestDatabaseFixture.CreateContext();
        var stockItem = new StockItem
        {
            QuantityOnHand = 5,
            QuantityReserved = 6 // Mevcut stoktan fazla rezervasyon! (CHECK kısıtını ihlal eder)
        };
        context.StockItems.Add(stockItem);

        // Act & Assert
        var exception = await Should.ThrowAsync<DbUpdateException>(async () =>
        {
            await context.SaveChangesAsync();
        });

        exception.InnerException.ShouldNotBeNull();
        exception.InnerException.Message.ShouldContain("CK_stock_item_quantity_reserved_within_on_hand");
    }
}
