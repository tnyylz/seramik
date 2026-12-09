using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Seramik.Domain.Modules.GiftCards;

namespace Seramik.Infrastructure.Persistence.Configurations;

public class GiftCardConfiguration : IEntityTypeConfiguration<GiftCard>
{
    public void Configure(EntityTypeBuilder<GiftCard> builder)
    {
        builder.HasKey(gc => gc.Id);
        builder.Property(gc => gc.Version).IsRowVersion();

        builder.Property(gc => gc.CodeHash).HasMaxLength(128).IsRequired();
        builder.Property(gc => gc.LastFourChars).HasMaxLength(4).IsRequired();
        builder.Property(gc => gc.HmacKeyVersion).HasDefaultValue((short)1).IsRequired();
        builder.Property(gc => gc.Status).HasConversion<string>().HasMaxLength(50).IsRequired();
        builder.Property(gc => gc.RecipientEmail).HasMaxLength(256);
        builder.Property(gc => gc.RecipientName).HasMaxLength(150);
        builder.Property(gc => gc.Message).HasMaxLength(500);

        builder.Property(gc => gc.InitialBalance).HasPrecision(12, 2);
        builder.Property(gc => gc.CurrentBalance).HasPrecision(12, 2);
        builder.Property(gc => gc.Currency).HasMaxLength(3).IsRequired();

        builder.ToTable(t =>
        {
            t.HasCheckConstraint("CK_gift_card_current_balance_non_negative", "current_balance >= 0");
            t.HasCheckConstraint("CK_gift_card_current_balance_within_initial", "current_balance <= initial_balance");
            t.HasCheckConstraint("CK_gift_card_initial_balance_positive", "initial_balance > 0");
        });

        builder.HasIndex(gc => gc.CodeHash).IsUnique();
        builder.HasIndex(gc => gc.IssuedToUserId);
        builder.HasIndex(gc => gc.OrderId);
    }
}

public class GiftCardTransactionConfiguration : IEntityTypeConfiguration<GiftCardTransaction>
{
    public void Configure(EntityTypeBuilder<GiftCardTransaction> builder)
    {
        builder.HasKey(gct => gct.Id);
        builder.Property(gct => gct.TransactionType).HasConversion<string>().HasMaxLength(50).IsRequired();
        builder.Property(gct => gct.Amount).HasPrecision(12, 2);
        builder.Property(gct => gct.BalanceAfter).HasPrecision(12, 2);

        builder.ToTable(t =>
        {
            t.HasCheckConstraint("CK_gift_card_transaction_amount_positive", "amount > 0");
            t.HasCheckConstraint("CK_gift_card_transaction_balance_after_non_negative", "balance_after >= 0");
        });

        builder.HasOne(gct => gct.GiftCard)
            .WithMany(gc => gc.Transactions)
            .HasForeignKey(gct => gct.GiftCardId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class DiscountCodeConfiguration : IEntityTypeConfiguration<DiscountCode>
{
    public void Configure(EntityTypeBuilder<DiscountCode> builder)
    {
        builder.HasKey(dc => dc.Id);
        builder.Property(dc => dc.Version).IsRowVersion();
        builder.Property(dc => dc.Code).HasMaxLength(50).IsRequired();
        builder.Property(dc => dc.DiscountType).HasConversion<string>().HasMaxLength(50).IsRequired();
        builder.Property(dc => dc.Value).HasPrecision(12, 2);
        builder.Property(dc => dc.Currency).HasMaxLength(3).IsRequired();
        builder.Property(dc => dc.MinOrderAmount).HasPrecision(12, 2);

        builder.ToTable(t =>
        {
            t.HasCheckConstraint("CK_discount_code_value_positive", "value > 0");
            t.HasCheckConstraint("CK_discount_code_usage_count_non_negative", "usage_count >= 0");
            t.HasCheckConstraint("CK_discount_code_usage_within_limit", "max_usage_count IS NULL OR usage_count <= max_usage_count");
            t.HasCheckConstraint("CK_discount_code_dates", "valid_until IS NULL OR valid_from IS NULL OR valid_from < valid_until");
        });

        builder.HasIndex(dc => dc.Code).IsUnique();
    }
}

public class DiscountRedemptionConfiguration : IEntityTypeConfiguration<DiscountRedemption>
{
    public void Configure(EntityTypeBuilder<DiscountRedemption> builder)
    {
        builder.HasKey(dr => dr.Id);
        builder.Property(dr => dr.DiscountAmount).HasPrecision(12, 2);

        builder.ToTable(t =>
        {
            t.HasCheckConstraint("CK_discount_redemption_amount_positive", "discount_amount > 0");
        });

        builder.HasOne(dr => dr.DiscountCode)
            .WithMany(dc => dc.Redemptions)
            .HasForeignKey(dr => dr.DiscountCodeId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
