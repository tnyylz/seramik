using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Seramik.Domain.Modules.Orders;

namespace Seramik.Infrastructure.Persistence.Configurations;

public class AddressConfiguration : IEntityTypeConfiguration<Address>
{
    public void Configure(EntityTypeBuilder<Address> builder)
    {
        builder.HasKey(a => a.Id);
        builder.Property(a => a.FirstName).HasMaxLength(100).IsRequired();
        builder.Property(a => a.LastName).HasMaxLength(100).IsRequired();
        builder.Property(a => a.Phone).HasMaxLength(30).IsRequired();
        builder.Property(a => a.AddressLine1).HasMaxLength(300).IsRequired();
        builder.Property(a => a.AddressLine2).HasMaxLength(300);
        builder.Property(a => a.City).HasMaxLength(100).IsRequired();
        builder.Property(a => a.District).HasMaxLength(100).IsRequired();
        builder.Property(a => a.PostalCode).HasMaxLength(20);
        builder.Property(a => a.Country).HasMaxLength(100).IsRequired();

        builder.HasIndex(a => a.UserId);
        builder.HasQueryFilter(a => !a.IsDeleted);
    }
}

public class OrderConfiguration : IEntityTypeConfiguration<Order>
{
    public void Configure(EntityTypeBuilder<Order> builder)
    {
        builder.HasKey(o => o.Id);
        builder.Property(o => o.Version).IsRowVersion();

        builder.Property(o => o.OrderNumber).HasMaxLength(50).IsRequired();
        builder.Property(o => o.ContactEmail).HasMaxLength(256).IsRequired();
        builder.Property(o => o.ContactPhone).HasMaxLength(30).IsRequired();
        builder.Property(o => o.Status).HasConversion<string>().HasMaxLength(50).IsRequired();

        builder.Property(o => o.Subtotal).HasPrecision(12, 2);
        builder.Property(o => o.ShippingCost).HasPrecision(12, 2);
        builder.Property(o => o.DiscountAmount).HasPrecision(12, 2);
        builder.Property(o => o.GiftCardAmount).HasPrecision(12, 2);
        builder.Property(o => o.TotalAmount).HasPrecision(12, 2);
        builder.Property(o => o.Currency).HasMaxLength(3).IsRequired();

        builder.ToTable(t =>
        {
            t.HasCheckConstraint("CK_order_subtotal_non_negative", "subtotal >= 0");
            t.HasCheckConstraint("CK_order_shipping_cost_non_negative", "shipping_cost >= 0");
            t.HasCheckConstraint("CK_order_discount_amount_non_negative", "discount_amount >= 0");
            t.HasCheckConstraint("CK_order_gift_card_amount_non_negative", "gift_card_amount >= 0");
            t.HasCheckConstraint("CK_order_total_amount_non_negative", "total_amount >= 0");
        });

        builder.Property(o => o.GiftNote).HasMaxLength(500);
        builder.Property(o => o.LegalDocumentVersion).HasMaxLength(30);

        builder.Property(o => o.ShippingFirstName).HasMaxLength(100).IsRequired();
        builder.Property(o => o.ShippingLastName).HasMaxLength(100).IsRequired();
        builder.Property(o => o.ShippingPhone).HasMaxLength(30).IsRequired();
        builder.Property(o => o.ShippingAddressLine1).HasMaxLength(300).IsRequired();
        builder.Property(o => o.ShippingAddressLine2).HasMaxLength(300);
        builder.Property(o => o.ShippingCity).HasMaxLength(100).IsRequired();
        builder.Property(o => o.ShippingDistrict).HasMaxLength(100).IsRequired();
        builder.Property(o => o.ShippingPostalCode).HasMaxLength(20);
        builder.Property(o => o.ShippingCountry).HasMaxLength(100).IsRequired();

        builder.Property(o => o.BillingFirstName).HasMaxLength(100).IsRequired();
        builder.Property(o => o.BillingLastName).HasMaxLength(100).IsRequired();
        builder.Property(o => o.BillingPhone).HasMaxLength(30).IsRequired();
        builder.Property(o => o.BillingAddressLine1).HasMaxLength(300).IsRequired();
        builder.Property(o => o.BillingAddressLine2).HasMaxLength(300);
        builder.Property(o => o.BillingCity).HasMaxLength(100).IsRequired();
        builder.Property(o => o.BillingDistrict).HasMaxLength(100).IsRequired();
        builder.Property(o => o.BillingPostalCode).HasMaxLength(20);
        builder.Property(o => o.BillingCountry).HasMaxLength(100).IsRequired();

        builder.HasIndex(o => o.OrderNumber).IsUnique();
        builder.HasIndex(o => o.UserId);
        builder.HasIndex(o => o.Status);
        builder.HasIndex(o => o.CreatedAt);
    }
}

public class OrderItemConfiguration : IEntityTypeConfiguration<OrderItem>
{
    public void Configure(EntityTypeBuilder<OrderItem> builder)
    {
        builder.HasKey(oi => oi.Id);
        builder.Property(oi => oi.ItemKind).HasConversion<string>().HasMaxLength(50).IsRequired();
        builder.Property(oi => oi.GiftCardRecipientEmail).HasMaxLength(256);
        builder.Property(oi => oi.GiftCardRecipientName).HasMaxLength(150);
        builder.Property(oi => oi.GiftCardMessage).HasMaxLength(500);
        builder.Property(oi => oi.ProductNameSnapshot).HasMaxLength(250).IsRequired();
        builder.Property(oi => oi.VariantNameSnapshot).HasMaxLength(200);
        builder.Property(oi => oi.ImageUrlSnapshot).HasMaxLength(500);
        builder.Property(oi => oi.UnitPriceSnapshot).HasPrecision(12, 2);
        builder.Property(oi => oi.TotalPrice).HasPrecision(12, 2);
        builder.Property(oi => oi.Currency).HasMaxLength(3).IsRequired();

        builder.ToTable(t =>
        {
            t.HasCheckConstraint("CK_order_item_quantity_positive", "quantity > 0");
            t.HasCheckConstraint("CK_order_item_unit_price_non_negative", "unit_price_snapshot >= 0");
            t.HasCheckConstraint("CK_order_item_total_price_non_negative", "total_price >= 0");
        });

        builder.HasOne(oi => oi.Order)
            .WithMany(o => o.Items)
            .HasForeignKey(oi => oi.OrderId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class OrderStatusHistoryConfiguration : IEntityTypeConfiguration<OrderStatusHistory>
{
    public void Configure(EntityTypeBuilder<OrderStatusHistory> builder)
    {
        builder.HasKey(osh => osh.Id);
        builder.Property(osh => osh.FromStatus).HasConversion<string>().HasMaxLength(50).IsRequired();
        builder.Property(osh => osh.ToStatus).HasConversion<string>().HasMaxLength(50).IsRequired();
        builder.Property(osh => osh.Note).HasMaxLength(500);

        builder.HasOne(osh => osh.Order)
            .WithMany(o => o.StatusHistory)
            .HasForeignKey(osh => osh.OrderId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class ShipmentConfiguration : IEntityTypeConfiguration<Shipment>
{
    public void Configure(EntityTypeBuilder<Shipment> builder)
    {
        builder.HasKey(s => s.Id);
        builder.Property(s => s.CarrierName).HasMaxLength(100).IsRequired();
        builder.Property(s => s.TrackingNumber).HasMaxLength(100).IsRequired();
        builder.Property(s => s.TrackingUrl).HasMaxLength(500);
        builder.Property(s => s.Status).HasConversion<string>().HasMaxLength(50).IsRequired();

        builder.HasOne(s => s.Order)
            .WithMany(o => o.Shipments)
            .HasForeignKey(s => s.OrderId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
