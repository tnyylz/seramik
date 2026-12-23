using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Seramik.Domain.Modules.CustomOrders;

namespace Seramik.Infrastructure.Persistence.Configurations;

public class CustomOrderRequestConfiguration : IEntityTypeConfiguration<CustomOrderRequest>
{
    public void Configure(EntityTypeBuilder<CustomOrderRequest> builder)
    {
        builder.HasKey(cor => cor.Id);
        builder.Property(cor => cor.Version).IsRowVersion();
        builder.Property(cor => cor.RequestNumber).HasMaxLength(50).IsRequired();
        builder.Property(cor => cor.GuestEmail).HasMaxLength(256);
        builder.Property(cor => cor.GuestName).HasMaxLength(150);
        builder.Property(cor => cor.GuestPhone).HasMaxLength(30);
        builder.Property(cor => cor.Description).HasColumnType("text").IsRequired();
        builder.Property(cor => cor.BudgetMin).HasPrecision(12, 2);
        builder.Property(cor => cor.BudgetMax).HasPrecision(12, 2);
        builder.Property(cor => cor.Currency).HasMaxLength(3).IsRequired();
        builder.Property(cor => cor.AdminNote).HasMaxLength(1000);
        builder.Property(cor => cor.Status).HasConversion<string>().HasMaxLength(50).IsRequired();

        builder.ToTable(t =>
        {
            t.HasCheckConstraint("CK_custom_order_request_budget_min_non_negative", "budget_min IS NULL OR budget_min >= 0");
            t.HasCheckConstraint("CK_custom_order_request_budget_max_non_negative", "budget_max IS NULL OR budget_max >= 0");
            t.HasCheckConstraint("CK_custom_order_request_budget_range", "budget_min IS NULL OR budget_max IS NULL OR budget_max >= budget_min");
        });

        builder.HasIndex(cor => cor.RequestNumber).IsUnique();
        builder.HasIndex(cor => cor.UserId);
        builder.HasIndex(cor => cor.Status);
    }
}

public class CustomOrderQuoteConfiguration : IEntityTypeConfiguration<CustomOrderQuote>
{
    public void Configure(EntityTypeBuilder<CustomOrderQuote> builder)
    {
        builder.HasKey(coq => coq.Id);
        builder.Property(coq => coq.Version).IsRowVersion();
        builder.Property(coq => coq.QuoteNumber).HasMaxLength(50).IsRequired();
        builder.Property(coq => coq.Amount).HasPrecision(12, 2);
        builder.Property(coq => coq.Currency).HasMaxLength(3).IsRequired();
        builder.Property(coq => coq.Status).HasConversion<string>().HasMaxLength(50).IsRequired();

        builder.ToTable(t =>
        {
            t.HasCheckConstraint("CK_custom_order_quote_amount_positive", "amount > 0");
            t.HasCheckConstraint("CK_custom_order_quote_days_positive", "estimated_production_days > 0");
        });

        builder.HasIndex(coq => coq.QuoteNumber).IsUnique();

        builder.HasOne(coq => coq.CustomOrderRequest)
            .WithMany(cor => cor.Quotes)
            .HasForeignKey(coq => coq.CustomOrderRequestId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class CustomOrderAttachmentConfiguration : IEntityTypeConfiguration<CustomOrderAttachment>
{
    public void Configure(EntityTypeBuilder<CustomOrderAttachment> builder)
    {
        builder.HasKey(coa => coa.Id);
        builder.Property(coa => coa.StorageKey).HasMaxLength(500).IsRequired();
        builder.Property(coa => coa.OriginalFileName).HasMaxLength(255).IsRequired();
        builder.Property(coa => coa.ContentType).HasMaxLength(100).IsRequired();

        builder.HasOne(coa => coa.CustomOrderRequest)
            .WithMany(cor => cor.Attachments)
            .HasForeignKey(coa => coa.CustomOrderRequestId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class CustomOrderStatusHistoryConfiguration : IEntityTypeConfiguration<CustomOrderStatusHistory>
{
    public void Configure(EntityTypeBuilder<CustomOrderStatusHistory> builder)
    {
        builder.HasKey(cosh => cosh.Id);
        builder.Property(cosh => cosh.FromStatus).HasConversion<string>().HasMaxLength(50).IsRequired();
        builder.Property(cosh => cosh.ToStatus).HasConversion<string>().HasMaxLength(50).IsRequired();
        builder.Property(cosh => cosh.Note).HasMaxLength(500);

        builder.HasOne(cosh => cosh.CustomOrderRequest)
            .WithMany(cor => cor.StatusHistory)
            .HasForeignKey(cosh => cosh.CustomOrderRequestId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
