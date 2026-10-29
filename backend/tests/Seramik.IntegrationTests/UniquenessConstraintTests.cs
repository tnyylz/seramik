using Microsoft.EntityFrameworkCore;
using Seramik.Domain.Modules.Catalog;
using Seramik.Domain.Modules.Favorites;
using Seramik.Domain.Modules.Reviews;
using Shouldly;
using Xunit;

namespace Seramik.IntegrationTests;

public class UniquenessConstraintTests
{
    [Fact]
    public async Task Review_DuplicateUserAndProduct_ViolatesUniqueConstraint()
    {
        // Arrange
        await using var context = TestDatabaseFixture.CreateContext();

        var category = new Category { IsActive = true };
        context.Categories.Add(category);

        var product = new Product
        {
            CategoryId = category.Id,
            ProductType = ProductType.Multiple,
            BasePrice = 100m,
            Currency = "TRY"
        };
        context.Products.Add(product);
        await context.SaveChangesAsync();

        var userId = Guid.CreateVersion7();

        // 1. İnceleme
        var review1 = new Review
        {
            ProductId = product.Id,
            UserId = userId,
            Rating = 5,
            Title = "Harika",
            Body = "Çok beğendim.",
            Status = ReviewStatus.Approved
        };
        context.Reviews.Add(review1);
        await context.SaveChangesAsync();

        // 2. İnceleme (Aynı kullanıcı, aynı ürün - ihlal!)
        var review2 = new Review
        {
            ProductId = product.Id,
            UserId = userId,
            Rating = 4,
            Title = "İkinci Yorum",
            Body = "Tekrar yazmak istedim.",
            Status = ReviewStatus.Pending
        };
        context.Reviews.Add(review2);

        // Act & Assert
        var exception = await Should.ThrowAsync<DbUpdateException>(async () =>
        {
            await context.SaveChangesAsync();
        });

        exception.InnerException.ShouldNotBeNull();
        exception.InnerException.Message.ShouldContain("ix_reviews_user_id_product_id");

        // Temizlik
        await using var cleanupContext = TestDatabaseFixture.CreateContext();
        var r1 = await cleanupContext.Reviews.FindAsync(review1.Id);
        if (r1 is not null) cleanupContext.Reviews.Remove(r1);
        var p = await cleanupContext.Products.FindAsync(product.Id);
        if (p is not null) cleanupContext.Products.Remove(p);
        var c = await cleanupContext.Categories.FindAsync(category.Id);
        if (c is not null) cleanupContext.Categories.Remove(c);
        await cleanupContext.SaveChangesAsync();
    }

    [Fact]
    public async Task Favorite_DuplicateUserAndProduct_ViolatesUniqueConstraint()
    {
        // Arrange
        await using var context = TestDatabaseFixture.CreateContext();

        var category = new Category { IsActive = true };
        context.Categories.Add(category);

        var product = new Product
        {
            CategoryId = category.Id,
            ProductType = ProductType.Multiple,
            BasePrice = 200m,
            Currency = "TRY"
        };
        context.Products.Add(product);
        await context.SaveChangesAsync();

        var userId = Guid.CreateVersion7();

        // 1. Favori
        var fav1 = new Favorite
        {
            ProductId = product.Id,
            UserId = userId
        };
        context.Favorites.Add(fav1);
        await context.SaveChangesAsync();

        // 2. Favori (Aynı kullanıcı, aynı ürün)
        var fav2 = new Favorite
        {
            ProductId = product.Id,
            UserId = userId
        };
        context.Favorites.Add(fav2);

        // Act & Assert
        var exception = await Should.ThrowAsync<DbUpdateException>(async () =>
        {
            await context.SaveChangesAsync();
        });

        exception.InnerException.ShouldNotBeNull();
        exception.InnerException.Message.ShouldContain("ix_favorites_user_id_product_id");

        // Temizlik
        await using var cleanupContext = TestDatabaseFixture.CreateContext();
        var f1 = await cleanupContext.Favorites.FindAsync(fav1.Id);
        if (f1 is not null) cleanupContext.Favorites.Remove(f1);
        var p = await cleanupContext.Products.FindAsync(product.Id);
        if (p is not null) cleanupContext.Products.Remove(p);
        var c = await cleanupContext.Categories.FindAsync(category.Id);
        if (c is not null) cleanupContext.Categories.Remove(c);
        await cleanupContext.SaveChangesAsync();
    }

    [Fact]
    public async Task ProductTranslation_DuplicateLocaleAndSlug_ViolatesUniqueConstraint()
    {
        // Arrange
        await using var context = TestDatabaseFixture.CreateContext();

        var category = new Category { IsActive = true };
        context.Categories.Add(category);

        var product1 = new Product
        {
            CategoryId = category.Id,
            ProductType = ProductType.Multiple,
            BasePrice = 150m,
            Currency = "TRY",
            Translations =
            {
                new ProductTranslation
                {
                    Locale = "tr",
                    Name = "Ürün 1",
                    Slug = "ayni-slug-test"
                }
            }
        };

        var product2 = new Product
        {
            CategoryId = category.Id,
            ProductType = ProductType.Multiple,
            BasePrice = 250m,
            Currency = "TRY",
            Translations =
            {
                new ProductTranslation
                {
                    Locale = "tr", // Aynı locale ve aynı slug!
                    Name = "Ürün 2",
                    Slug = "ayni-slug-test"
                }
            }
        };

        context.Products.AddRange(product1, product2);

        // Act & Assert
        var exception = await Should.ThrowAsync<DbUpdateException>(async () =>
        {
            await context.SaveChangesAsync();
        });

        exception.InnerException.ShouldNotBeNull();
        exception.InnerException.Message.ShouldContain("ix_product_translations_locale_slug");

        // Temizlik
        await using var cleanupContext = TestDatabaseFixture.CreateContext();
        var c = await cleanupContext.Categories.FindAsync(category.Id);
        if (c is not null) cleanupContext.Categories.Remove(c);
        await cleanupContext.SaveChangesAsync();
    }
}
