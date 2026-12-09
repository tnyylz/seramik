using Microsoft.EntityFrameworkCore;
using Npgsql;
using Seramik.Domain.Modules.Bookings;
using Seramik.Domain.Modules.Catalog;
using Seramik.Domain.Modules.GiftCards;
using Seramik.Domain.Modules.Inventory;
using Seramik.Domain.Modules.Orders;
using Seramik.Domain.Modules.Payments;
using Shouldly;
using Xunit;

namespace Seramik.IntegrationTests;

public class AdditionalConstraintTests
{
    [Fact]
    public async Task StockReservation_ExclusiveItemDoubleReservation_ViolatesPartialUniqueIndex()
    {
        await using var context = TestDatabaseFixture.CreateContext();

        var category = new Category { IsActive = true };
        context.Categories.Add(category);

        var product = new Product
        {
            CategoryId = category.Id,
            ProductType = ProductType.Unique,
            BasePrice = 500m,
            Currency = "TRY"
        };
        context.Products.Add(product);

        var stockItem = new StockItem
        {
            ProductId = product.Id,
            QuantityOnHand = 1,
            QuantityReserved = 0
        };
        context.StockItems.Add(stockItem);
        await context.SaveChangesAsync();

        // 1. Tek seferlik parça için Aktif rezervasyon
        var res1 = new StockReservation
        {
            StockItemId = stockItem.Id,
            Quantity = 1,
            Status = StockReservationStatus.Active,
            IsExclusive = true,
            ExpiresAt = DateTimeOffset.UtcNow.AddMinutes(15)
        };
        context.StockReservations.Add(res1);
        await context.SaveChangesAsync();

        // 2. Aynı stockItem için ikinci bir Aktif rezervasyon (ihlal edilmeli!)
        var res2 = new StockReservation
        {
            StockItemId = stockItem.Id,
            Quantity = 1,
            Status = StockReservationStatus.Active,
            IsExclusive = true,
            ExpiresAt = DateTimeOffset.UtcNow.AddMinutes(15)
        };
        context.StockReservations.Add(res2);

        var exception = await Should.ThrowAsync<DbUpdateException>(async () =>
        {
            await context.SaveChangesAsync();
        });

        exception.InnerException.ShouldNotBeNull();
        exception.InnerException.Message.ShouldContain("ix_stock_reservations_exclusive");

        // Temizlik
        await using var cleanup = TestDatabaseFixture.CreateContext();
        var r1 = await cleanup.StockReservations.FindAsync(res1.Id);
        if (r1 is not null) cleanup.StockReservations.Remove(r1);
        var s = await cleanup.StockItems.FindAsync(stockItem.Id);
        if (s is not null) cleanup.StockItems.Remove(s);
        var p = await cleanup.Products.FindAsync(product.Id);
        if (p is not null) cleanup.Products.Remove(p);
        var c = await cleanup.Categories.FindAsync(category.Id);
        if (c is not null) cleanup.Categories.Remove(c);
        await cleanup.SaveChangesAsync();
    }

    [Fact]
    public async Task Payment_DuplicateConversationId_ViolatesUniqueConstraint()
    {
        await using var context = TestDatabaseFixture.CreateContext();

        var order1 = new Order
        {
            OrderNumber = "ORD-TEST-PAY-1",
            Subtotal = 100m,
            TotalAmount = 100m,
            Currency = "TRY"
        };
        var order2 = new Order
        {
            OrderNumber = "ORD-TEST-PAY-2",
            Subtotal = 200m,
            TotalAmount = 200m,
            Currency = "TRY"
        };
        context.Orders.AddRange(order1, order2);
        await context.SaveChangesAsync();

        var sharedConvId = "conv-unique-" + Guid.NewGuid();

        var payment1 = new Payment
        {
            OrderId = order1.Id,
            ConversationId = sharedConvId,
            IyzicoPaymentId = "iyzico-pay-1-" + Guid.NewGuid(),
            Amount = 100m,
            Currency = "TRY",
            Status = PaymentStatus.Paid
        };
        context.Payments.Add(payment1);
        await context.SaveChangesAsync();

        var payment2 = new Payment
        {
            OrderId = order2.Id,
            ConversationId = sharedConvId, // Aynı conversationId!
            IyzicoPaymentId = "iyzico-pay-2-" + Guid.NewGuid(),
            Amount = 200m,
            Currency = "TRY",
            Status = PaymentStatus.Paid
        };
        context.Payments.Add(payment2);

        var exception = await Should.ThrowAsync<DbUpdateException>(async () =>
        {
            await context.SaveChangesAsync();
        });

        exception.InnerException.ShouldNotBeNull();
        exception.InnerException.Message.ShouldContain("ix_payments_conversation_id");

        // Temizlik
        await using var cleanup = TestDatabaseFixture.CreateContext();
        var py1 = await cleanup.Payments.FindAsync(payment1.Id);
        if (py1 is not null) cleanup.Payments.Remove(py1);
        var o1 = await cleanup.Orders.FindAsync(order1.Id);
        if (o1 is not null) cleanup.Orders.Remove(o1);
        var o2 = await cleanup.Orders.FindAsync(order2.Id);
        if (o2 is not null) cleanup.Orders.Remove(o2);
        await cleanup.SaveChangesAsync();
    }

    [Fact]
    public async Task GiftCard_NegativeBalance_ViolatesCheckConstraint()
    {
        await using var context = TestDatabaseFixture.CreateContext();

        var giftCard = new GiftCard
        {
            CodeHash = "fakehash1234567890",
            LastFourChars = "1234",
            InitialBalance = 100m,
            CurrentBalance = -10m, // CHECK kısıtını ihlal etmeli!
            Currency = "TRY",
            IsActive = true,
            ExpiresAt = DateTimeOffset.UtcNow.AddYears(1)
        };
        context.GiftCards.Add(giftCard);

        var exception = await Should.ThrowAsync<DbUpdateException>(async () =>
        {
            await context.SaveChangesAsync();
        });

        exception.InnerException.ShouldNotBeNull();
        exception.InnerException.Message.ShouldContain("CK_gift_card_current_balance_non_negative");
    }

    [Fact]
    public async Task SoftDeletedProduct_DoesNotDropOrderItemRowsWhenQueryingOrder()
    {
        await using var context = TestDatabaseFixture.CreateContext();

        var category = new Category { IsActive = true };
        context.Categories.Add(category);

        var product = new Product
        {
            CategoryId = category.Id,
            ProductType = ProductType.Multiple,
            BasePrice = 300m,
            Currency = "TRY",
            IsDeleted = false
        };
        context.Products.Add(product);
        await context.SaveChangesAsync();

        var order = new Order
        {
            OrderNumber = "ORD-SOFT-DELETE-TEST",
            Subtotal = 300m,
            TotalAmount = 300m,
            Currency = "TRY",
            Items =
            {
                new OrderItem
                {
                    ProductId = product.Id,
                    ProductNameSnapshot = "Seramik Vazo",
                    UnitPriceSnapshot = 300m,
                    TotalPrice = 300m,
                    Quantity = 1,
                    Currency = "TRY"
                }
            }
        };
        context.Orders.Add(order);
        await context.SaveChangesAsync();

        // 1. Ürünü soft-delete yap
        product.IsDeleted = true;
        await context.SaveChangesAsync();

        // 2. Yeni DbContext ile Siparişi ve Items'ı yükle
        await using var queryContext = TestDatabaseFixture.CreateContext();
        var fetchedOrder = await queryContext.Orders
            .Include(o => o.Items)
            .FirstOrDefaultAsync(o => o.Id == order.Id);

        fetchedOrder.ShouldNotBeNull();
        fetchedOrder.Items.Count.ShouldBe(1);
        fetchedOrder.Items.First().ProductNameSnapshot.ShouldBe("Seramik Vazo");

        // Temizlik
        await using var cleanup = TestDatabaseFixture.CreateContext();
        var ord = await cleanup.Orders.Include(o => o.Items).FirstOrDefaultAsync(o => o.Id == order.Id);
        if (ord is not null)
        {
            cleanup.OrderItems.RemoveRange(ord.Items);
            cleanup.Orders.Remove(ord);
        }
        var p = await cleanup.Products.IgnoreQueryFilters().FirstOrDefaultAsync(p => p.Id == product.Id);
        if (p is not null) cleanup.Products.Remove(p);
        var c = await cleanup.Categories.FindAsync(category.Id);
        if (c is not null) cleanup.Categories.Remove(c);
        await cleanup.SaveChangesAsync();
    }

    [Fact]
    public async Task Payment_DuplicateIyzicoPaymentId_ViolatesUniqueConstraint()
    {
        await using var context = TestDatabaseFixture.CreateContext();

        var order1 = new Order { OrderNumber = "ORD-TEST-IYZ-1-" + Guid.NewGuid().ToString("N")[..6], ContactEmail = "a@b.com", ContactPhone = "555", Subtotal = 100m, TotalAmount = 100m, Currency = "TRY" };
        var order2 = new Order { OrderNumber = "ORD-TEST-IYZ-2-" + Guid.NewGuid().ToString("N")[..6], ContactEmail = "a@b.com", ContactPhone = "555", Subtotal = 100m, TotalAmount = 100m, Currency = "TRY" };
        context.Orders.AddRange(order1, order2);
        await context.SaveChangesAsync();

        var sharedIyzicoId = "iyz-" + Guid.NewGuid();
        var p1 = new Payment { OrderId = order1.Id, ConversationId = "conv-1-" + Guid.NewGuid(), IyzicoPaymentId = sharedIyzicoId, Amount = 100m, Currency = "TRY", Status = PaymentStatus.Paid };
        context.Payments.Add(p1);
        await context.SaveChangesAsync();

        var p2 = new Payment { OrderId = order2.Id, ConversationId = "conv-2-" + Guid.NewGuid(), IyzicoPaymentId = sharedIyzicoId, Amount = 100m, Currency = "TRY", Status = PaymentStatus.Paid };
        context.Payments.Add(p2);

        var ex = await Should.ThrowAsync<DbUpdateException>(async () => await context.SaveChangesAsync());
        ex.InnerException.ShouldNotBeNull();
        ex.InnerException.Message.ShouldContain("ix_payments_iyzico_payment_id");

        await using var cleanup = TestDatabaseFixture.CreateContext();
        var py1 = await cleanup.Payments.FindAsync(p1.Id);
        if (py1 is not null) cleanup.Payments.Remove(py1);
        var o1 = await cleanup.Orders.FindAsync(order1.Id);
        if (o1 is not null) cleanup.Orders.Remove(o1);
        var o2 = await cleanup.Orders.FindAsync(order2.Id);
        if (o2 is not null) cleanup.Orders.Remove(o2);
        await cleanup.SaveChangesAsync();
    }

    [Fact]
    public async Task Payment_OrderXorBookingCheck_RejectsBothNullAndBothSet()
    {
        await using var context = TestDatabaseFixture.CreateContext();

        // 1. İkisi de NULL
        var pBothNull = new Payment
        {
            OrderId = null,
            BookingId = null,
            ConversationId = "conv-xor-null-" + Guid.NewGuid(),
            Amount = 50m,
            Currency = "TRY",
            Status = PaymentStatus.Pending
        };
        context.Payments.Add(pBothNull);

        var ex1 = await Should.ThrowAsync<DbUpdateException>(async () => await context.SaveChangesAsync());
        ex1.InnerException.ShouldNotBeNull();
        ex1.InnerException.Message.ShouldContain("CK_payment_order_xor_booking");

        // 2. İkisi de dolu
        await using var context2 = TestDatabaseFixture.CreateContext();
        var pBothSet = new Payment
        {
            OrderId = Guid.CreateVersion7(),
            BookingId = Guid.CreateVersion7(),
            ConversationId = "conv-xor-both-" + Guid.NewGuid(),
            Amount = 50m,
            Currency = "TRY",
            Status = PaymentStatus.Pending
        };
        context2.Payments.Add(pBothSet);

        var ex2 = await Should.ThrowAsync<DbUpdateException>(async () => await context2.SaveChangesAsync());
        ex2.InnerException.ShouldNotBeNull();
        ex2.InnerException.Message.ShouldContain("CK_payment_order_xor_booking");
    }

    [Fact]
    public async Task Session_NullLocationOrInactiveSession_AllowsOverlappingTimeslots()
    {
        await using var context = TestDatabaseFixture.CreateContext();

        var location = new Location { Name = "Atölye Test", Address = "Adres", City = "İstanbul" };
        context.Locations.Add(location);
        await context.SaveChangesAsync();

        var service = new Service { LocationId = location.Id, PaymentMode = BookingPaymentMode.None, Price = 0m, Currency = "TRY", DefaultCapacity = 5, DurationMinutes = 60 };
        context.Services.Add(service);
        await context.SaveChangesAsync();

        var baseTime = new DateTimeOffset(DateTime.UtcNow.Date.AddDays(15).AddHours(12), TimeSpan.Zero);

        // 1. location_id NULL olan iki oturum aynı saatte çakışabilmeli
        var online1 = new Session { ServiceId = service.Id, LocationId = null, StartsAt = baseTime, EndsAt = baseTime.AddHours(2), Capacity = 10, IsActive = true };
        var online2 = new Session { ServiceId = service.Id, LocationId = null, StartsAt = baseTime, EndsAt = baseTime.AddHours(2), Capacity = 10, IsActive = true };

        // 2. is_active = false olan oturumun saatine yeni aktif oturum açılabilmeli
        var inactive = new Session { ServiceId = service.Id, LocationId = location.Id, StartsAt = baseTime, EndsAt = baseTime.AddHours(2), Capacity = 5, IsActive = false };
        var active = new Session { ServiceId = service.Id, LocationId = location.Id, StartsAt = baseTime, EndsAt = baseTime.AddHours(2), Capacity = 5, IsActive = true };

        context.Sessions.AddRange(online1, online2, inactive, active);
        await context.SaveChangesAsync();

        online1.Id.ShouldNotBe(Guid.Empty);
        active.Id.ShouldNotBe(Guid.Empty);

        // Temizlik
        await using var cleanup = TestDatabaseFixture.CreateContext();
        cleanup.Sessions.RemoveRange(
            (await cleanup.Sessions.FindAsync(online1.Id))!,
            (await cleanup.Sessions.FindAsync(online2.Id))!,
            (await cleanup.Sessions.FindAsync(inactive.Id))!,
            (await cleanup.Sessions.FindAsync(active.Id))!);
        cleanup.Services.Remove((await cleanup.Services.FindAsync(service.Id))!);
        cleanup.Locations.Remove((await cleanup.Locations.FindAsync(location.Id))!);
        await cleanup.SaveChangesAsync();
    }

    [Fact]
    public async Task DiscountCode_CaseInsensitiveCode_ViolatesUpperUniqueIndex()
    {
        await using var context = TestDatabaseFixture.CreateContext();

        var suffix = Guid.NewGuid().ToString("N")[..4];
        var d1 = new DiscountCode { Code = "yaz10_" + suffix, DiscountType = DiscountType.Percentage, Value = 10m, Currency = "TRY" };
        context.DiscountCodes.Add(d1);
        await context.SaveChangesAsync();

        var d2 = new DiscountCode { Code = "YAZ10_" + suffix.ToUpperInvariant(), DiscountType = DiscountType.Percentage, Value = 10m, Currency = "TRY" };
        context.DiscountCodes.Add(d2);

        var ex = await Should.ThrowAsync<DbUpdateException>(async () => await context.SaveChangesAsync());
        ex.InnerException.ShouldNotBeNull();
        ex.InnerException.Message.ShouldContain("ix_discount_codes_code_upper");

        await using var cleanup = TestDatabaseFixture.CreateContext();
        var item = await cleanup.DiscountCodes.FindAsync(d1.Id);
        if (item is not null) cleanup.DiscountCodes.Remove(item);
        await cleanup.SaveChangesAsync();
    }

    [Fact]
    public async Task Schema_PartialAndFunctionalIndexes_ExistInPgIndexes()
    {
        await using var conn = new NpgsqlConnection(TestDatabaseFixture.TestConnectionString);
        await conn.OpenAsync();

        await using var cmd = new NpgsqlCommand(
            "SELECT indexname FROM pg_indexes WHERE indexname IN ('ix_bookings_expires_at', 'ix_discount_codes_code_upper')",
            conn);
        var found = new List<string>();
        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            found.Add(reader.GetString(0));
        }

        found.ShouldContain("ix_bookings_expires_at");
        found.ShouldContain("ix_discount_codes_code_upper");
    }
}
