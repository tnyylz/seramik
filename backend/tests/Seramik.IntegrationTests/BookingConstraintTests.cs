using Microsoft.EntityFrameworkCore;
using Seramik.Domain.Modules.Bookings;
using Shouldly;
using Xunit;

namespace Seramik.IntegrationTests;

public class BookingConstraintTests
{
    [Fact]
    public async Task Session_OverlappingTimeslots_ViolatesExclusionConstraint()
    {
        // Arrange
        await using var context = TestDatabaseFixture.CreateContext();

        var location = new Location
        {
            Name = "Test Atölyesi",
            Address = "Test Cad. No: 1",
            City = "İstanbul"
        };
        context.Locations.Add(location);
        await context.SaveChangesAsync();

        var service = new Service
        {
            LocationId = location.Id,
            PaymentMode = BookingPaymentMode.Full,
            Price = 500m,
            Currency = "TRY",
            DefaultCapacity = 5,
            DurationMinutes = 60
        };
        context.Services.Add(service);
        await context.SaveChangesAsync();

        var baseTime = new DateTimeOffset(DateTime.UtcNow.Date.AddDays(7).AddHours(14), TimeSpan.Zero);

        // Oturum 1: 14:00 - 16:00
        var session1 = new Session
        {
            ServiceId = service.Id,
            LocationId = location.Id,
            StartsAt = baseTime,
            EndsAt = baseTime.AddHours(2),
            Capacity = 5,
            BookedCount = 0
        };
        context.Sessions.Add(session1);
        await context.SaveChangesAsync();

        // Oturum 2: 15:00 - 17:00 (Aynı hizmet için Oturum 1 ile çakışıyor!)
        var session2 = new Session
        {
            ServiceId = service.Id,
            LocationId = location.Id,
            StartsAt = baseTime.AddHours(1), // Çakışan başlangıç
            EndsAt = baseTime.AddHours(3),
            Capacity = 5,
            BookedCount = 0
        };
        context.Sessions.Add(session2);

        // Act & Assert - btree_gist exclusion constraint (session_no_overlap) ihlal edilmelidir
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
        var serv = await cleanupContext.Services.FindAsync(service.Id);
        if (serv is not null) cleanupContext.Services.Remove(serv);
        var loc = await cleanupContext.Locations.FindAsync(location.Id);
        if (loc is not null) cleanupContext.Locations.Remove(loc);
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
