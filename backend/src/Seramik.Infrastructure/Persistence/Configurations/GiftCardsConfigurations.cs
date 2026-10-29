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
        builder.Property(gc => gc.InitialBalance).HasPrecision(12, 2);
        builder.Property(gc => gc.CurrentBalance).HasPrecision(12, 2);
        builder.Property(gc => gc.Currency).HasMaxLength(3).IsRequired();

        builder.HasIndex(gc => gc.CodeHash).IsUnique();
        builder.HasIndex(gc => gc.IssuedToUserId);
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
        builder.Property(dc => dc.Code).HasMaxLength(50).IsRequired();
        builder.Property(dc => dc.DiscountType).HasConversion<string>().HasMaxLength(50).IsRequired();
        builder.Property(dc => dc.Value).HasPrecision(12, 2);
        builder.Property(dc => dc.Currency).HasMaxLength(3).IsRequired();
        builder.Property(dc => dc.MinOrderAmount).HasPrecision(12, 2);

        builder.HasIndex(dc => dc.Code).IsUnique();
    }
}

public class DiscountRedemptionConfiguration : IEntityTypeConfiguration<DiscountRedemption>
{
    public void Configure(EntityTypeBuilder<DiscountRedemption> builder)
    {
        builder.HasKey(dr => dr.Id);
        builder.Property(dr => dr.DiscountAmount).HasPrecision(12, 2);

        builder.HasOne(dr => dr.DiscountCode)
            .WithMany(dc => dc.Redemptions)
            .HasForeignKey(dr => dr.DiscountCodeId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
