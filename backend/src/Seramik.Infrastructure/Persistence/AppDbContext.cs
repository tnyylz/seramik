using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Seramik.Application.Common.Interfaces;
using Seramik.Domain.Common;
using Seramik.Domain.Modules.Audit;
using Seramik.Domain.Modules.Bookings;
using Seramik.Domain.Modules.Cart;
using Seramik.Domain.Modules.Catalog;
using Seramik.Domain.Modules.Content;
using Seramik.Domain.Modules.CustomOrders;
using Seramik.Domain.Modules.Favorites;
using Seramik.Domain.Modules.GiftCards;
using Seramik.Domain.Modules.Identity;
using Seramik.Domain.Modules.Inventory;
using Seramik.Domain.Modules.Notifications;
using Seramik.Domain.Modules.Orders;
using Seramik.Domain.Modules.Payments;
using Seramik.Domain.Modules.Reviews;
using Seramik.Infrastructure.Identity;

namespace Seramik.Infrastructure.Persistence;

public class AppDbContext : IdentityDbContext<ApplicationUser, ApplicationRole, Guid>, IAppDbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    // Catalog
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<CategoryTranslation> CategoryTranslations => Set<CategoryTranslation>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<ProductTranslation> ProductTranslations => Set<ProductTranslation>();
    public DbSet<ProductVariant> ProductVariants => Set<ProductVariant>();
    public DbSet<ProductImage> ProductImages => Set<ProductImage>();
    public DbSet<Tag> Tags => Set<Tag>();
    public DbSet<ProductTag> ProductTags => Set<ProductTag>();
    public DbSet<Collection> Collections => Set<Collection>();
    public DbSet<CollectionTranslation> CollectionTranslations => Set<CollectionTranslation>();
    public DbSet<CollectionProduct> CollectionProducts => Set<CollectionProduct>();

    // Inventory
    public DbSet<StockItem> StockItems => Set<StockItem>();
    public DbSet<StockReservation> StockReservations => Set<StockReservation>();
    public DbSet<StockMovement> StockMovements => Set<StockMovement>();

    // Cart
    public DbSet<Cart> Carts => Set<Cart>();
    public DbSet<CartItem> CartItems => Set<CartItem>();

    // Orders
    public DbSet<Address> Addresses => Set<Address>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();
    public DbSet<OrderStatusHistory> OrderStatusHistories => Set<OrderStatusHistory>();
    public DbSet<Shipment> Shipments => Set<Shipment>();

    // Payments
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<PaymentEvent> PaymentEvents => Set<PaymentEvent>();
    public DbSet<PaymentRefund> PaymentRefunds => Set<PaymentRefund>();

    // CustomOrders
    public DbSet<CustomOrderRequest> CustomOrderRequests => Set<CustomOrderRequest>();
    public DbSet<CustomOrderQuote> CustomOrderQuotes => Set<CustomOrderQuote>();
    public DbSet<CustomOrderAttachment> CustomOrderAttachments => Set<CustomOrderAttachment>();
    public DbSet<CustomOrderStatusHistory> CustomOrderStatusHistories => Set<CustomOrderStatusHistory>();

    // Bookings
    public DbSet<Location> Locations => Set<Location>();
    public DbSet<Service> Services => Set<Service>();
    public DbSet<ServiceTranslation> ServiceTranslations => Set<ServiceTranslation>();
    public DbSet<AvailabilityRule> AvailabilityRules => Set<AvailabilityRule>();
    public DbSet<AvailabilityException> AvailabilityExceptions => Set<AvailabilityException>();
    public DbSet<Session> Sessions => Set<Session>();
    public DbSet<Booking> Bookings => Set<Booking>();

    // GiftCards
    public DbSet<GiftCard> GiftCards => Set<GiftCard>();
    public DbSet<GiftCardTransaction> GiftCardTransactions => Set<GiftCardTransaction>();
    public DbSet<DiscountCode> DiscountCodes => Set<DiscountCode>();
    public DbSet<DiscountRedemption> DiscountRedemptions => Set<DiscountRedemption>();

    // Reviews
    public DbSet<Review> Reviews => Set<Review>();
    public DbSet<ReviewImage> ReviewImages => Set<ReviewImage>();

    // Favorites
    public DbSet<Favorite> Favorites => Set<Favorite>();

    // Notifications
    public DbSet<BackInStockSubscription> BackInStockSubscriptions => Set<BackInStockSubscription>();
    public DbSet<EmailOutbox> EmailOutboxes => Set<EmailOutbox>();

    // Content
    public DbSet<Page> Pages => Set<Page>();
    public DbSet<PageTranslation> PageTranslations => Set<PageTranslation>();
    public DbSet<BlogPost> BlogPosts => Set<BlogPost>();
    public DbSet<BlogPostTranslation> BlogPostTranslations => Set<BlogPostTranslation>();
    public DbSet<GalleryItem> GalleryItems => Set<GalleryItem>();
    public DbSet<GalleryItemTranslation> GalleryItemTranslations => Set<GalleryItemTranslation>();

    // Identity (Consent)
    public DbSet<ConsentRecord> ConsentRecords => Set<ConsentRecord>();

    // Audit
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<SiteSetting> SiteSettings => Set<SiteSetting>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        // btree_gist extension for PostgreSQL exclusion constraint
        builder.HasPostgresExtension("btree_gist");

        // Sipariş, özel talep, teklif ve randevu numarası sıraları
        builder.HasSequence<long>("order_number_seq").StartsAt(1).IncrementsBy(1);
        builder.HasSequence<long>("custom_order_number_seq").StartsAt(1).IncrementsBy(1);
        builder.HasSequence<long>("quote_number_seq").StartsAt(1).IncrementsBy(1);
        builder.HasSequence<long>("booking_number_seq").StartsAt(1).IncrementsBy(1);

        // Tüm entity konfigürasyonlarını yükle
        builder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

        // Identity tablolarını snake_case ile yeniden adlandır
        builder.Entity<ApplicationUser>(b => b.ToTable("users"));
        builder.Entity<ApplicationRole>(b => b.ToTable("roles"));
        builder.Entity<IdentityUserRole<Guid>>(b => b.ToTable("user_roles"));
        builder.Entity<IdentityUserClaim<Guid>>(b => b.ToTable("user_claims"));
        builder.Entity<IdentityUserLogin<Guid>>(b => b.ToTable("user_logins"));
        builder.Entity<IdentityRoleClaim<Guid>>(b => b.ToTable("role_claims"));
        builder.Entity<IdentityUserToken<Guid>>(b => b.ToTable("user_tokens"));

        // Cascade delete'leri engelle (CartItem hariç tutuldu)
        foreach (var relationship in builder.Model.GetEntityTypes().SelectMany(e => e.GetForeignKeys()))
        {
            if (relationship.DeclaringEntityType.ClrType != typeof(CartItem))
            {
                relationship.DeleteBehavior = DeleteBehavior.Restrict;
            }
        }
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        var entries = ChangeTracker.Entries<BaseEntity>();
        var now = DateTimeOffset.UtcNow;

        foreach (var entry in entries)
        {
            if (entry.State == EntityState.Added)
            {
                if (entry.Entity.CreatedAt == default)
                {
                    entry.Entity.CreatedAt = now;
                }
            }
            else if (entry.State == EntityState.Modified)
            {
                entry.Entity.UpdatedAt = now;
            }
        }

        return base.SaveChangesAsync(cancellationToken);
    }
}
