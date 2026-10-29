using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Seramik.Domain.Modules.Inventory;

namespace Seramik.Infrastructure.Persistence.Configurations;

public class StockItemConfiguration : IEntityTypeConfiguration<StockItem>
{
    public void Configure(EntityTypeBuilder<StockItem> builder)
    {
        builder.HasKey(s => s.Id);

        // xmin concurrency token
        builder.Property(s => s.Version).IsRowVersion();

        // Stok CHECK kısıtları
        builder.ToTable(t =>
        {
            t.HasCheckConstraint("CK_stock_item_quantity_on_hand_non_negative", "quantity_on_hand >= 0");
            t.HasCheckConstraint("CK_stock_item_quantity_reserved_non_negative", "quantity_reserved >= 0");
            t.HasCheckConstraint("CK_stock_item_available_stock_non_negative", "quantity_on_hand - quantity_reserved >= 0");
        });

        // Ürün/Varyant bazlı tekil stok satırı
        builder.HasIndex(s => s.ProductId)
            .IsUnique()
            .HasFilter("product_variant_id IS NULL");

        builder.HasIndex(s => s.ProductVariantId)
            .IsUnique()
            .HasFilter("product_variant_id IS NOT NULL");
    }
}

public class StockReservationConfiguration : IEntityTypeConfiguration<StockReservation>
{
    public void Configure(EntityTypeBuilder<StockReservation> builder)
    {
        builder.HasKey(sr => sr.Id);
        builder.Property(sr => sr.Version).IsRowVersion();
        builder.Property(sr => sr.Status).HasConversion<string>().HasMaxLength(50).IsRequired();

        builder.ToTable(t =>
        {
            t.HasCheckConstraint("CK_stock_reservation_quantity_positive", "quantity > 0");
        });

        // Tekil ürünler için DB seviyesinde aktif mükerrer rezervasyon engeli (Partial Unique Index)
        builder.HasIndex(sr => sr.StockItemId)
            .IsUnique()
            .HasFilter("status = 'Active' AND is_exclusive = true")
            .HasDatabaseName("ix_stock_reservations_exclusive");

        builder.HasIndex(sr => new { sr.Status, sr.ExpiresAt });
        builder.HasIndex(sr => sr.CartId);

        builder.HasOne(sr => sr.StockItem)
            .WithMany(s => s.Reservations)
            .HasForeignKey(sr => sr.StockItemId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class StockMovementConfiguration : IEntityTypeConfiguration<StockMovement>
{
    public void Configure(EntityTypeBuilder<StockMovement> builder)
    {
        builder.HasKey(sm => sm.Id);
        builder.Property(sm => sm.MovementType).HasConversion<string>().HasMaxLength(50).IsRequired();
        builder.Property(sm => sm.ReferenceType).HasMaxLength(100);
        builder.Property(sm => sm.Note).HasMaxLength(500);

        builder.ToTable(t =>
        {
            t.HasCheckConstraint("CK_stock_movement_quantity_non_zero", "quantity <> 0");
        });

        builder.HasOne(sm => sm.StockItem)
            .WithMany(s => s.Movements)
            .HasForeignKey(sm => sm.StockItemId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
