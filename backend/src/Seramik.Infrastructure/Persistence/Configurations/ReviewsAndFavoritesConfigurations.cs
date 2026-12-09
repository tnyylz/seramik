using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Seramik.Domain.Modules.Favorites;
using Seramik.Domain.Modules.Reviews;

namespace Seramik.Infrastructure.Persistence.Configurations;

public class ReviewConfiguration : IEntityTypeConfiguration<Review>
{
    public void Configure(EntityTypeBuilder<Review> builder)
    {
        builder.HasKey(r => r.Id);
        builder.Property(r => r.DisplayName).HasMaxLength(150).IsRequired();
        builder.Property(r => r.Title).HasMaxLength(200);
        builder.Property(r => r.Body).HasColumnType("text").IsRequired();
        builder.Property(r => r.Status).HasConversion<string>().HasMaxLength(50).IsRequired();
        builder.Property(r => r.RejectionReason).HasMaxLength(500);

        builder.ToTable(t =>
        {
            t.HasCheckConstraint("CK_review_rating_range", "rating >= 1 AND rating <= 5");
        });

        // Bir kullanıcı bir ürüne yalnızca 1 inceleme yazabilir
        builder.HasIndex(r => new { r.UserId, r.ProductId }).IsUnique();
        builder.HasIndex(r => new { r.ProductId, r.Status });
        builder.HasIndex(r => r.OrderItemId);

        builder.HasOne(r => r.OrderItem)
            .WithMany()
            .HasForeignKey(r => r.OrderItemId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasQueryFilter(r => !r.IsDeleted);
    }
}

public class ReviewImageConfiguration : IEntityTypeConfiguration<ReviewImage>
{
    public void Configure(EntityTypeBuilder<ReviewImage> builder)
    {
        builder.HasKey(ri => ri.Id);
        builder.Property(ri => ri.StorageKey).HasMaxLength(500).IsRequired();
        builder.Property(ri => ri.AltText).HasMaxLength(200);

        builder.HasOne(ri => ri.Review)
            .WithMany(r => r.Images)
            .HasForeignKey(ri => ri.ReviewId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class FavoriteConfiguration : IEntityTypeConfiguration<Favorite>
{
    public void Configure(EntityTypeBuilder<Favorite> builder)
    {
        builder.HasKey(f => f.Id);

        // Bir kullanıcı bir ürünü yalnızca 1 kez favoriye alabilir
        builder.HasIndex(f => new { f.UserId, f.ProductId }).IsUnique();
        builder.HasIndex(f => f.UserId);
    }
}
