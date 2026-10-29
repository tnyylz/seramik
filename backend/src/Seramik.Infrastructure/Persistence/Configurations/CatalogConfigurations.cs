using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Seramik.Domain.Modules.Catalog;

namespace Seramik.Infrastructure.Persistence.Configurations;

public class CategoryConfiguration : IEntityTypeConfiguration<Category>
{
    public void Configure(EntityTypeBuilder<Category> builder)
    {
        builder.HasKey(c => c.Id);
        builder.Property(c => c.ImageStorageKey).HasMaxLength(500);

        builder.HasOne(c => c.ParentCategory)
            .WithMany(c => c.SubCategories)
            .HasForeignKey(c => c.ParentCategoryId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasQueryFilter(c => !c.IsDeleted);
    }
}

public class CategoryTranslationConfiguration : IEntityTypeConfiguration<CategoryTranslation>
{
    public void Configure(EntityTypeBuilder<CategoryTranslation> builder)
    {
        builder.HasKey(ct => ct.Id);
        builder.Property(ct => ct.Locale).HasMaxLength(10).IsRequired();
        builder.Property(ct => ct.Name).HasMaxLength(200).IsRequired();
        builder.Property(ct => ct.Slug).HasMaxLength(250).IsRequired();
        builder.Property(ct => ct.MetaTitle).HasMaxLength(300);
        builder.Property(ct => ct.MetaDescription).HasMaxLength(500);

        builder.HasIndex(ct => new { ct.Locale, ct.Slug }).IsUnique();

        builder.HasOne(ct => ct.Category)
            .WithMany(c => c.Translations)
            .HasForeignKey(ct => ct.CategoryId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    public void Configure(EntityTypeBuilder<Product> builder)
    {
        builder.HasKey(p => p.Id);
        builder.Property(p => p.ProductType).HasConversion<string>().HasMaxLength(50).IsRequired();
        builder.Property(p => p.BasePrice).HasPrecision(12, 2);
        builder.Property(p => p.Currency).HasMaxLength(3).IsRequired();

        builder.ToTable(t =>
        {
            t.HasCheckConstraint("CK_product_base_price_non_negative", "base_price >= 0");
            t.HasCheckConstraint("CK_product_production_days_positive", "estimated_production_days IS NULL OR estimated_production_days > 0");
        });

        builder.HasIndex(p => new { p.CategoryId, p.IsDeleted, p.IsActive });
        builder.HasIndex(p => new { p.ProductType, p.IsActive });

        builder.HasOne(p => p.Category)
            .WithMany(c => c.Products)
            .HasForeignKey(p => p.CategoryId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasQueryFilter(p => !p.IsDeleted);
    }
}

public class ProductTranslationConfiguration : IEntityTypeConfiguration<ProductTranslation>
{
    public void Configure(EntityTypeBuilder<ProductTranslation> builder)
    {
        builder.HasKey(pt => pt.Id);
        builder.Property(pt => pt.Locale).HasMaxLength(10).IsRequired();
        builder.Property(pt => pt.Name).HasMaxLength(250).IsRequired();
        builder.Property(pt => pt.Slug).HasMaxLength(300).IsRequired();
        builder.Property(pt => pt.MetaTitle).HasMaxLength(300);
        builder.Property(pt => pt.MetaDescription).HasMaxLength(500);

        builder.HasIndex(pt => new { pt.Locale, pt.Slug }).IsUnique();

        builder.HasOne(pt => pt.Product)
            .WithMany(p => p.Translations)
            .HasForeignKey(pt => pt.ProductId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class ProductVariantConfiguration : IEntityTypeConfiguration<ProductVariant>
{
    public void Configure(EntityTypeBuilder<ProductVariant> builder)
    {
        builder.HasKey(pv => pv.Id);
        builder.Property(pv => pv.Sku).HasMaxLength(100).IsRequired();
        builder.Property(pv => pv.OptionName).HasMaxLength(100).IsRequired();
        builder.Property(pv => pv.OptionValue).HasMaxLength(100).IsRequired();
        builder.Property(pv => pv.Price).HasPrecision(12, 2);
        builder.Property(pv => pv.Currency).HasMaxLength(3).IsRequired();

        builder.ToTable(t =>
        {
            t.HasCheckConstraint("CK_product_variant_price_non_negative", "price >= 0");
        });

        builder.HasIndex(pv => pv.Sku).IsUnique();
        builder.HasIndex(pv => new { pv.ProductId, pv.IsActive });

        builder.HasOne(pv => pv.Product)
            .WithMany(p => p.Variants)
            .HasForeignKey(pv => pv.ProductId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class ProductImageConfiguration : IEntityTypeConfiguration<ProductImage>
{
    public void Configure(EntityTypeBuilder<ProductImage> builder)
    {
        builder.HasKey(pi => pi.Id);
        builder.Property(pi => pi.StorageKey).HasMaxLength(500).IsRequired();
        builder.Property(pi => pi.AltTextTr).HasMaxLength(300);
        builder.Property(pi => pi.AltTextEn).HasMaxLength(300);

        builder.HasIndex(pi => new { pi.ProductId, pi.IsPrimary });

        builder.HasOne(pi => pi.Product)
            .WithMany(p => p.Images)
            .HasForeignKey(pi => pi.ProductId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(pi => pi.ProductVariant)
            .WithMany(pv => pv.Images)
            .HasForeignKey(pi => pi.ProductVariantId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class TagConfiguration : IEntityTypeConfiguration<Tag>
{
    public void Configure(EntityTypeBuilder<Tag> builder)
    {
        builder.HasKey(t => t.Id);
        builder.Property(t => t.Name).HasMaxLength(100).IsRequired();
        builder.Property(t => t.Slug).HasMaxLength(120).IsRequired();

        builder.HasIndex(t => t.Name).IsUnique();
        builder.HasIndex(t => t.Slug).IsUnique();
    }
}

public class ProductTagConfiguration : IEntityTypeConfiguration<ProductTag>
{
    public void Configure(EntityTypeBuilder<ProductTag> builder)
    {
        builder.HasKey(pt => new { pt.ProductId, pt.TagId });

        builder.HasOne(pt => pt.Product)
            .WithMany(p => p.ProductTags)
            .HasForeignKey(pt => pt.ProductId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(pt => pt.Tag)
            .WithMany(t => t.ProductTags)
            .HasForeignKey(pt => pt.TagId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class CollectionConfiguration : IEntityTypeConfiguration<Collection>
{
    public void Configure(EntityTypeBuilder<Collection> builder)
    {
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Slug).HasMaxLength(150).IsRequired();
        builder.HasIndex(c => c.Slug).IsUnique();

        builder.HasQueryFilter(c => !c.IsDeleted);
    }
}

public class CollectionTranslationConfiguration : IEntityTypeConfiguration<CollectionTranslation>
{
    public void Configure(EntityTypeBuilder<CollectionTranslation> builder)
    {
        builder.HasKey(ct => ct.Id);
        builder.Property(ct => ct.Locale).HasMaxLength(10).IsRequired();
        builder.Property(ct => ct.Name).HasMaxLength(200).IsRequired();

        builder.HasOne(ct => ct.Collection)
            .WithMany(c => c.Translations)
            .HasForeignKey(ct => ct.CollectionId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class CollectionProductConfiguration : IEntityTypeConfiguration<CollectionProduct>
{
    public void Configure(EntityTypeBuilder<CollectionProduct> builder)
    {
        builder.HasKey(cp => new { cp.CollectionId, cp.ProductId });

        builder.HasOne(cp => cp.Collection)
            .WithMany(c => c.CollectionProducts)
            .HasForeignKey(cp => cp.CollectionId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(cp => cp.Product)
            .WithMany(p => p.CollectionProducts)
            .HasForeignKey(cp => cp.ProductId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
