using Microsoft.EntityFrameworkCore;
using Seramik.Domain.Modules.Bookings;
using Shouldly;
using Xunit;

namespace Seramik.IntegrationTests;

public class BookingConstraintTests
{
    [Fact]
    public async Task Session_SameLocationOverlappingTimeslots_DifferentServices_ViolatesExclusionConstraint()
    {
        // Arrange
        await using var context = TestDatabaseFixture.CreateContext();

        var location = new Location
        {
            Name = "Ortak Atölye Mekânı",
            Address = "Mekân Cad. No: 10",
            City = "İstanbul"
        };
        context.Locations.Add(location);
        await context.SaveChangesAsync();

        // 2 Farklı Hizmet (Aynı Mekânda)
        var service1 = new Service
        {
            LocationId = location.Id,
            PaymentMode = BookingPaymentMode.Full,
            Price = 500m,
            Currency = "TRY",
            DefaultCapacity = 5,
            DurationMinutes = 120
        };
        var service2 = new Service
        {
            LocationId = location.Id,
            PaymentMode = BookingPaymentMode.Full,
            Price = 600m,
            Currency = "TRY",
            DefaultCapacity = 8,
            DurationMinutes = 120
        };
        context.Services.AddRange(service1, service2);
        await context.SaveChangesAsync();

        var baseTime = new DateTimeOffset(DateTime.UtcNow.Date.AddDays(7).AddHours(14), TimeSpan.Zero);

        // Oturum 1: Hizmet 1, Mekân 1, 14:00 - 16:00
        var session1 = new Session
        {
            ServiceId = service1.Id,
            LocationId = location.Id,
            StartsAt = baseTime,
            EndsAt = baseTime.AddHours(2),
            Capacity = 5,
            BookedCount = 0,
            IsActive = true
        };
        context.Sessions.Add(session1);
        await context.SaveChangesAsync();

        // Oturum 2: Hizmet 2 (Farklı hizmet!), AYNI Mekân, 15:00 - 17:00 (Çakışan saat)
        var session2 = new Session
        {
            ServiceId = service2.Id,
            LocationId = location.Id,
            StartsAt = baseTime.AddHours(1),
            EndsAt = baseTime.AddHours(3),
            Capacity = 8,
            BookedCount = 0,
            IsActive = true
        };
        context.Sessions.Add(session2);

        // Act & Assert - Mekân çakışmasından ötürü session_no_overlap exclusion constraint ihlal edilmeli
        var exception = await Should.ThrowAsync<DbUpdateException>(async () =>
        {
            await context.SaveChangesAsync();
        });

        exception.InnerException.ShouldNotBeNull();
        exception.InnerException.Message.ShouldContain("session_no_overlap");

        // Temizlik
        await using var cleanupContext = TestDatabaseFixture.CreateContext();
        var s1 = await cleanupContext.Sessions.FindAsync(session1.Id);
        if (s1 is not null) cleanupContext.Sessions.Remove(s1);
        var serv1 = await cleanupContext.Services.FindAsync(service1.Id);
        if (serv1 is not null) cleanupContext.Services.Remove(serv1);
        var serv2 = await cleanupContext.Services.FindAsync(service2.Id);
        if (serv2 is not null) cleanupContext.Services.Remove(serv2);
        var loc = await cleanupContext.Locations.FindAsync(location.Id);
        if (loc is not null) cleanupContext.Locations.Remove(loc);
        await cleanupContext.SaveChangesAsync();
    }

    [Fact]
    public async Task Session_DifferentLocationsOverlappingTimeslots_Allowed()
    {
        // Arrange
        await using var context = TestDatabaseFixture.CreateContext();

        var location1 = new Location { Name = "Kadıköy Atölye", Address = "Adres 1", City = "İstanbul" };
        var location2 = new Location { Name = "Beşiktaş Atölye", Address = "Adres 2", City = "İstanbul" };
        context.Locations.AddRange(location1, location2);
        await context.SaveChangesAsync();

        var service1 = new Service
        {
            LocationId = location1.Id,
            PaymentMode = BookingPaymentMode.Full,
            Price = 400m,
            Currency = "TRY",
            DefaultCapacity = 6,
            DurationMinutes = 120
        };
        var service2 = new Service
        {
            LocationId = location2.Id,
            PaymentMode = BookingPaymentMode.Full,
            Price = 450m,
            Currency = "TRY",
            DefaultCapacity = 6,
            DurationMinutes = 120
        };
        context.Services.AddRange(service1, service2);
        await context.SaveChangesAsync();

        var baseTime = new DateTimeOffset(DateTime.UtcNow.Date.AddDays(8).AddHours(10), TimeSpan.Zero);

        // İki oturum tam aynı saatte, ancak FARKLI mekânlarda
        var session1 = new Session
        {
            ServiceId = service1.Id,
            LocationId = location1.Id,
            StartsAt = baseTime,
            EndsAt = baseTime.AddHours(2),
            Capacity = 6,
            BookedCount = 0,
            IsActive = true
        };
        var session2 = new Session
        {
            ServiceId = service2.Id,
            LocationId = location2.Id,
            StartsAt = baseTime,
            EndsAt = baseTime.AddHours(2),
            Capacity = 6,
            BookedCount = 0,
            IsActive = true
        };

        context.Sessions.AddRange(session1, session2);
        // Hata almadan kaydedebilmeli
        await context.SaveChangesAsync();

        session1.Id.ShouldNotBe(Guid.Empty);
        session2.Id.ShouldNotBe(Guid.Empty);

        // Temizlik
        await using var cleanupContext = TestDatabaseFixture.CreateContext();
        var s1 = await cleanupContext.Sessions.FindAsync(session1.Id);
        if (s1 is not null) cleanupContext.Sessions.Remove(s1);
        var s2 = await cleanupContext.Sessions.FindAsync(session2.Id);
        if (s2 is not null) cleanupContext.Sessions.Remove(s2);
        var serv1 = await cleanupContext.Services.FindAsync(service1.Id);
        if (serv1 is not null) cleanupContext.Services.Remove(serv1);
        var serv2 = await cleanupContext.Services.FindAsync(service2.Id);
        if (serv2 is not null) cleanupContext.Services.Remove(serv2);
        var l1 = await cleanupContext.Locations.FindAsync(location1.Id);
        if (l1 is not null) cleanupContext.Locations.Remove(l1);
        var l2 = await cleanupContext.Locations.FindAsync(location2.Id);
        if (l2 is not null) cleanupContext.Locations.Remove(l2);
        await cleanupContext.SaveChangesAsync();
    }

    [Fact]
    public async Task Session_BookedCountExceedingCapacity_ViolatesCheckConstraint()
    {
        // Arrange
        await using var context = TestDatabaseFixture.CreateContext();

        var location = new Location
        {
            Name = "Kapasite Test Mekânı",
            Address = "Test Sok. No: 2",
            City = "İstanbul"
        };
        context.Locations.Add(location);
        await context.SaveChangesAsync();

        var service = new Service
        {
            LocationId = location.Id,
            PaymentMode = BookingPaymentMode.None,
            Price = 0m,
            Currency = "TRY",
            DefaultCapacity = 4,
            DurationMinutes = 60
        };
        context.Services.Add(service);
        await context.SaveChangesAsync();

        var baseTime = new DateTimeOffset(DateTime.UtcNow.Date.AddDays(10).AddHours(10), TimeSpan.Zero);

        // Kontenjan 3, ancak 4 kişi rezerve edilmeye çalışılıyor (CHECK ihlali)
        var invalidSession = new Session
        {
            ServiceId = service.Id,
            LocationId = location.Id,
            StartsAt = baseTime,
            EndsAt = baseTime.AddHours(1),
            Capacity = 3,
            BookedCount = 4 // Kapasiteyi aşıyor!
        };
        context.Sessions.Add(invalidSession);

        // Act & Assert
        var exception = await Should.ThrowAsync<DbUpdateException>(async () =>
        {
            await context.SaveChangesAsync();
        });

        exception.InnerException.ShouldNotBeNull();
        exception.InnerException.Message.ShouldContain("CK_session_booked_count_within_capacity");

        // Temizlik
        await using var cleanupContext = TestDatabaseFixture.CreateContext();
        var serv = await cleanupContext.Services.FindAsync(service.Id);
        if (serv is not null) cleanupContext.Services.Remove(serv);
        var loc = await cleanupContext.Locations.FindAsync(location.Id);
        if (loc is not null) cleanupContext.Locations.Remove(loc);
        await cleanupContext.SaveChangesAsync();
    }
}
