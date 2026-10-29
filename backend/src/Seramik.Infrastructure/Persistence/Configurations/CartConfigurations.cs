using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Seramik.Domain.Modules.Cart;

namespace Seramik.Infrastructure.Persistence.Configurations;

public class CartConfiguration : IEntityTypeConfiguration<Cart>
{
    public void Configure(EntityTypeBuilder<Cart> builder)
    {
        builder.HasKey(c => c.Id);
        builder.Property(c => c.GuestToken).HasMaxLength(128);

        builder.HasIndex(c => c.GuestToken);
        builder.HasIndex(c => c.UserId);
        builder.HasIndex(c => c.ExpiresAt);
    }
}

public class CartItemConfiguration : IEntityTypeConfiguration<CartItem>
{
    public void Configure(EntityTypeBuilder<CartItem> builder)
    {
        builder.HasKey(ci => ci.Id);
        builder.Property(ci => ci.UnitPriceSnapshot).HasPrecision(12, 2);
        builder.Property(ci => ci.Currency).HasMaxLength(3).IsRequired();

        builder.ToTable(t =>
        {
            t.HasCheckConstraint("CK_cart_item_quantity_positive", "quantity > 0");
            t.HasCheckConstraint("CK_cart_item_unit_price_non_negative", "unit_price_snapshot >= 0");
        });

        builder.HasOne(ci => ci.Cart)
            .WithMany(c => c.Items)
            .HasForeignKey(ci => ci.CartId)
            .OnDelete(DeleteBehavior.Cascade); // Sepet silinirse kalemleri silinir
    }
}
