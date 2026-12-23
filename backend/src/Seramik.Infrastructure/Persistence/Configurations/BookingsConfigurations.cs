using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Seramik.Domain.Modules.Bookings;

namespace Seramik.Infrastructure.Persistence.Configurations;

public class LocationConfiguration : IEntityTypeConfiguration<Location>
{
    public void Configure(EntityTypeBuilder<Location> builder)
    {
        builder.HasKey(l => l.Id);
        builder.Property(l => l.Name).HasMaxLength(150).IsRequired();
        builder.Property(l => l.Address).HasMaxLength(300).IsRequired();
        builder.Property(l => l.City).HasMaxLength(100).IsRequired();
    }
}

public class ServiceConfiguration : IEntityTypeConfiguration<Service>
{
    public void Configure(EntityTypeBuilder<Service> builder)
    {
        builder.HasKey(s => s.Id);
        builder.Property(s => s.PaymentMode).HasConversion<string>().HasMaxLength(50).IsRequired();
        builder.Property(s => s.DepositType).HasConversion<string>().HasMaxLength(50);
        builder.Property(s => s.DepositAmount).HasPrecision(12, 2);
        builder.Property(s => s.Price).HasPrecision(12, 2);
        builder.Property(s => s.Currency).HasMaxLength(3).IsRequired();

        builder.ToTable(t =>
        {
            t.HasCheckConstraint("CK_service_price_non_negative", "price >= 0");
            t.HasCheckConstraint("CK_service_deposit_amount_non_negative", "deposit_amount IS NULL OR deposit_amount >= 0");
            t.HasCheckConstraint("CK_service_default_capacity_positive", "default_capacity > 0");
            t.HasCheckConstraint("CK_service_duration_positive", "duration_minutes > 0");
            t.HasCheckConstraint("CK_service_cancellation_hours_non_negative", "cancellation_hours >= 0");
        });

        builder.HasOne(s => s.Location)
            .WithMany(l => l.Services)
            .HasForeignKey(s => s.LocationId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasQueryFilter(s => !s.IsDeleted);
    }
}

public class ServiceTranslationConfiguration : IEntityTypeConfiguration<ServiceTranslation>
{
    public void Configure(EntityTypeBuilder<ServiceTranslation> builder)
    {
        builder.HasKey(st => st.Id);
        builder.Property(st => st.Locale).HasMaxLength(10).IsRequired();
        builder.Property(st => st.Name).HasMaxLength(200).IsRequired();
        builder.Property(st => st.Slug).HasMaxLength(200).IsRequired();
        builder.Property(st => st.MetaTitle).HasMaxLength(300);
        builder.Property(st => st.MetaDescription).HasMaxLength(500);

        builder.HasIndex(st => new { st.Locale, st.Slug }).IsUnique();

        builder.HasOne(st => st.Service)
            .WithMany(s => s.Translations)
            .HasForeignKey(st => st.ServiceId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class AvailabilityRuleConfiguration : IEntityTypeConfiguration<AvailabilityRule>
{
    public void Configure(EntityTypeBuilder<AvailabilityRule> builder)
    {
        builder.HasKey(ar => ar.Id);

        builder.HasOne(ar => ar.Service)
            .WithMany(s => s.AvailabilityRules)
            .HasForeignKey(ar => ar.ServiceId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class AvailabilityExceptionConfiguration : IEntityTypeConfiguration<AvailabilityException>
{
    public void Configure(EntityTypeBuilder<AvailabilityException> builder)
    {
        builder.HasKey(ae => ae.Id);
        builder.Property(ae => ae.Note).HasMaxLength(250);

        builder.HasOne(ae => ae.Service)
            .WithMany(s => s.AvailabilityExceptions)
            .HasForeignKey(ae => ae.ServiceId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class SessionConfiguration : IEntityTypeConfiguration<Session>
{
    public void Configure(EntityTypeBuilder<Session> builder)
    {
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Version).IsRowVersion();

        // Kontenjan ve zaman CHECK kısıtları
        builder.ToTable(t =>
        {
            t.HasCheckConstraint("CK_session_capacity_positive", "capacity > 0");
            t.HasCheckConstraint("CK_session_booked_count_non_negative", "booked_count >= 0");
            t.HasCheckConstraint("CK_session_booked_count_within_capacity", "booked_count <= capacity");
            t.HasCheckConstraint("CK_session_starts_before_ends", "starts_at < ends_at");
        });

        builder.HasIndex(s => new { s.ServiceId, s.StartsAt });
        builder.HasIndex(s => new { s.StartsAt, s.EndsAt });

        builder.HasOne(s => s.Service)
            .WithMany(serv => serv.Sessions)
            .HasForeignKey(s => s.ServiceId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(s => s.Location)
            .WithMany(l => l.Sessions)
            .HasForeignKey(s => s.LocationId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class BookingConfiguration : IEntityTypeConfiguration<Booking>
{
    public void Configure(EntityTypeBuilder<Booking> builder)
    {
        builder.HasKey(b => b.Id);
        builder.Property(b => b.Version).IsRowVersion();
        builder.Property(b => b.ReferenceCode).HasMaxLength(50).IsRequired();
        builder.Property(b => b.ContactEmail).HasMaxLength(256).IsRequired();
        builder.Property(b => b.ContactName).HasMaxLength(150).IsRequired();
        builder.Property(b => b.ContactPhone).HasMaxLength(30).IsRequired();
        builder.Property(b => b.PriceSnapshot).HasPrecision(12, 2);
        builder.Property(b => b.DepositAmountSnapshot).HasPrecision(12, 2);
        builder.Property(b => b.Currency).HasMaxLength(3).IsRequired();
        builder.Property(b => b.PaymentModeSnapshot).HasConversion<string>().HasMaxLength(50).IsRequired();
        builder.Property(b => b.Status).HasConversion<string>().HasMaxLength(50).IsRequired();
        builder.Property(b => b.Notes).HasMaxLength(500);
        builder.Property(b => b.CancellationReason).HasMaxLength(500);

        builder.ToTable(t =>
        {
            t.HasCheckConstraint("CK_booking_party_size_positive", "party_size > 0");
            t.HasCheckConstraint("CK_booking_price_snapshot_non_negative", "price_snapshot >= 0");
            t.HasCheckConstraint("CK_booking_deposit_snapshot_non_negative", "deposit_amount_snapshot IS NULL OR deposit_amount_snapshot >= 0");
        });

        builder.HasIndex(b => b.ReferenceCode).IsUnique();
        builder.HasIndex(b => new { b.SessionId, b.Status });
        builder.HasIndex(b => new { b.UserId, b.Status });
        builder.HasIndex(b => new { b.Status, b.ReminderSentAt });

        // expires_at üzerinde (status = 'PendingPayment') kısmi indeks
        builder.HasIndex(b => b.ExpiresAt)
            .HasFilter("status = 'PendingPayment'");

        builder.HasOne(b => b.Session)
            .WithMany(s => s.Bookings)
            .HasForeignKey(b => b.SessionId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
