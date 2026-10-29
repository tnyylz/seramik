using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Seramik.Domain.Modules.Content;

namespace Seramik.Infrastructure.Persistence.Configurations;

public class PageConfiguration : IEntityTypeConfiguration<Page>
{
    public void Configure(EntityTypeBuilder<Page> builder)
    {
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Slug).HasMaxLength(150).IsRequired();
        builder.HasIndex(p => p.Slug).IsUnique();

        builder.HasQueryFilter(p => !p.IsDeleted);
    }
}

public class PageTranslationConfiguration : IEntityTypeConfiguration<PageTranslation>
{
    public void Configure(EntityTypeBuilder<PageTranslation> builder)
    {
        builder.HasKey(pt => pt.Id);
        builder.Property(pt => pt.Locale).HasMaxLength(10).IsRequired();
        builder.Property(pt => pt.Title).HasMaxLength(250).IsRequired();
        builder.Property(pt => pt.Body).HasColumnType("text").IsRequired();
        builder.Property(pt => pt.MetaTitle).HasMaxLength(300);
        builder.Property(pt => pt.MetaDescription).HasMaxLength(500);

        builder.HasOne(pt => pt.Page)
            .WithMany(p => p.Translations)
            .HasForeignKey(pt => pt.PageId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class BlogPostConfiguration : IEntityTypeConfiguration<BlogPost>
{
    public void Configure(EntityTypeBuilder<BlogPost> builder)
    {
        builder.HasKey(bp => bp.Id);
        builder.Property(bp => bp.FeaturedImageStorageKey).HasMaxLength(500);

        builder.HasIndex(bp => new { bp.IsPublished, bp.PublishedAt });
        builder.HasQueryFilter(bp => !bp.IsDeleted);
    }
}

public class BlogPostTranslationConfiguration : IEntityTypeConfiguration<BlogPostTranslation>
{
    public void Configure(EntityTypeBuilder<BlogPostTranslation> builder)
    {
        builder.HasKey(bpt => bpt.Id);
        builder.Property(bpt => bpt.Locale).HasMaxLength(10).IsRequired();
        builder.Property(bpt => bpt.Title).HasMaxLength(250).IsRequired();
        builder.Property(bpt => bpt.Slug).HasMaxLength(300).IsRequired();
        builder.Property(bpt => bpt.Excerpt).HasMaxLength(500);
        builder.Property(bpt => bpt.Body).HasColumnType("text").IsRequired();
        builder.Property(bpt => bpt.MetaTitle).HasMaxLength(300);
        builder.Property(bpt => bpt.MetaDescription).HasMaxLength(500);

        builder.HasIndex(bpt => new { bpt.Locale, bpt.Slug }).IsUnique();

        builder.HasOne(bpt => bpt.BlogPost)
            .WithMany(bp => bp.Translations)
            .HasForeignKey(bpt => bpt.BlogPostId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class GalleryItemConfiguration : IEntityTypeConfiguration<GalleryItem>
{
    public void Configure(EntityTypeBuilder<GalleryItem> builder)
    {
        builder.HasKey(gi => gi.Id);
        builder.Property(gi => gi.StorageKey).HasMaxLength(500).IsRequired();

        builder.HasQueryFilter(gi => !gi.IsDeleted);
    }
}

public class GalleryItemTranslationConfiguration : IEntityTypeConfiguration<GalleryItemTranslation>
{
    public void Configure(EntityTypeBuilder<GalleryItemTranslation> builder)
    {
        builder.HasKey(git => git.Id);
        builder.Property(git => git.Locale).HasMaxLength(10).IsRequired();
        builder.Property(git => git.Title).HasMaxLength(200).IsRequired();
        builder.Property(git => git.Caption).HasMaxLength(500);

        builder.HasOne(git => git.GalleryItem)
            .WithMany(gi => gi.Translations)
            .HasForeignKey(git => git.GalleryItemId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
