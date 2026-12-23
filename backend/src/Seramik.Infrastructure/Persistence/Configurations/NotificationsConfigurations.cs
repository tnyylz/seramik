using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Seramik.Domain.Modules.Notifications;

namespace Seramik.Infrastructure.Persistence.Configurations;

public class BackInStockSubscriptionConfiguration : IEntityTypeConfiguration<BackInStockSubscription>
{
    public void Configure(EntityTypeBuilder<BackInStockSubscription> builder)
    {
        builder.HasKey(s => s.Id);
        builder.Property(s => s.GuestEmail).HasMaxLength(256);

        builder.HasIndex(s => new { s.ProductId, s.ProductVariantId, s.UserId })
            .IsUnique()
            .HasFilter("user_id IS NOT NULL");

        builder.HasIndex(s => new { s.ProductId, s.ProductVariantId, s.GuestEmail })
            .IsUnique()
            .HasFilter("guest_email IS NOT NULL");

        builder.HasIndex(s => new { s.ProductId, s.IsNotified });
    }
}

public class EmailOutboxConfiguration : IEntityTypeConfiguration<EmailOutbox>
{
    public void Configure(EntityTypeBuilder<EmailOutbox> builder)
    {
        builder.HasKey(e => e.Id);
        builder.Property(e => e.ToAddress).HasMaxLength(256).IsRequired();
        builder.Property(e => e.Subject).HasMaxLength(300).IsRequired();
        builder.Property(e => e.HtmlBody).HasColumnType("text").IsRequired();
        builder.Property(e => e.PlainTextBody).HasColumnType("text");
        builder.Property(e => e.CalendarIcs).HasColumnType("text");
        builder.Property(e => e.SensitivePayloadProtected).HasColumnType("text");
        builder.Property(e => e.Locale).HasMaxLength(10).IsRequired();
        builder.Property(e => e.Status).HasConversion<string>().HasMaxLength(50).IsRequired();
        builder.Property(e => e.LastError).HasColumnType("text");

        builder.HasIndex(e => new { e.Status, e.ScheduledAt });
    }
}
