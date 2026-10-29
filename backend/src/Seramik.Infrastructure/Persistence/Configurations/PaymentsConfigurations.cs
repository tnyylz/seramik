using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Seramik.Domain.Modules.Payments;

namespace Seramik.Infrastructure.Persistence.Configurations;

public class PaymentConfiguration : IEntityTypeConfiguration<Payment>
{
    public void Configure(EntityTypeBuilder<Payment> builder)
    {
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Version).IsRowVersion();

        builder.Property(p => p.Amount).HasPrecision(12, 2);
        builder.Property(p => p.Currency).HasMaxLength(3).IsRequired();
        builder.Property(p => p.Status).HasConversion<string>().HasMaxLength(50).IsRequired();
        builder.Property(p => p.Provider).HasMaxLength(50).IsRequired();
        builder.Property(p => p.IyzicoToken).HasMaxLength(200);
        builder.Property(p => p.IyzicoPaymentId).HasMaxLength(100);
        builder.Property(p => p.ConversationId).HasMaxLength(100).IsRequired();
        builder.Property(p => p.FailureReason).HasMaxLength(500);

        builder.ToTable(t =>
        {
            t.HasCheckConstraint("CK_payment_amount_positive", "amount > 0");
        });

        // Idempotency: conversation_id ve iyzico_payment_id tekil olmalı
        builder.HasIndex(p => p.ConversationId).IsUnique();
        builder.HasIndex(p => p.IyzicoPaymentId)
            .IsUnique()
            .HasFilter("iyzico_payment_id IS NOT NULL");

        builder.HasIndex(p => p.OrderId);
        builder.HasIndex(p => p.BookingId);
        builder.HasIndex(p => p.Status);
    }
}

public class PaymentEventConfiguration : IEntityTypeConfiguration<PaymentEvent>
{
    public void Configure(EntityTypeBuilder<PaymentEvent> builder)
    {
        builder.HasKey(pe => pe.Id);
        builder.Property(pe => pe.EventType).HasMaxLength(100).IsRequired();
        builder.Property(pe => pe.RawPayload).HasColumnType("text").IsRequired();
        builder.Property(pe => pe.RemoteIp).HasMaxLength(50);

        builder.HasOne(pe => pe.Payment)
            .WithMany(p => p.Events)
            .HasForeignKey(pe => pe.PaymentId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
