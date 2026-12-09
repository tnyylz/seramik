using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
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

namespace Seramik.Application.Common.Interfaces;

public interface IAppDbContext
{
    // Catalog
    DbSet<Category> Categories { get; }
    DbSet<CategoryTranslation> CategoryTranslations { get; }
    DbSet<Product> Products { get; }
    DbSet<ProductTranslation> ProductTranslations { get; }
    DbSet<ProductVariant> ProductVariants { get; }
    DbSet<ProductImage> ProductImages { get; }
    DbSet<Tag> Tags { get; }
    DbSet<ProductTag> ProductTags { get; }
    DbSet<Collection> Collections { get; }
    DbSet<CollectionTranslation> CollectionTranslations { get; }
    DbSet<CollectionProduct> CollectionProducts { get; }

    // Inventory
    DbSet<StockItem> StockItems { get; }
    DbSet<StockReservation> StockReservations { get; }
    DbSet<StockMovement> StockMovements { get; }

    // Cart
    DbSet<Cart> Carts { get; }
    DbSet<CartItem> CartItems { get; }

    // Orders
    DbSet<Address> Addresses { get; }
    DbSet<Order> Orders { get; }
    DbSet<OrderItem> OrderItems { get; }
    DbSet<OrderStatusHistory> OrderStatusHistories { get; }
    DbSet<Shipment> Shipments { get; }

    // Payments
    DbSet<Payment> Payments { get; }
    DbSet<PaymentEvent> PaymentEvents { get; }
    DbSet<PaymentRefund> PaymentRefunds { get; }

    // CustomOrders
    DbSet<CustomOrderRequest> CustomOrderRequests { get; }
    DbSet<CustomOrderQuote> CustomOrderQuotes { get; }
    DbSet<CustomOrderAttachment> CustomOrderAttachments { get; }
    DbSet<CustomOrderStatusHistory> CustomOrderStatusHistories { get; }

    // Bookings
    DbSet<Location> Locations { get; }
    DbSet<Service> Services { get; }
    DbSet<ServiceTranslation> ServiceTranslations { get; }
    DbSet<AvailabilityRule> AvailabilityRules { get; }
    DbSet<AvailabilityException> AvailabilityExceptions { get; }
    DbSet<Session> Sessions { get; }
    DbSet<Booking> Bookings { get; }

    // GiftCards
    DbSet<GiftCard> GiftCards { get; }
    DbSet<GiftCardTransaction> GiftCardTransactions { get; }
    DbSet<DiscountCode> DiscountCodes { get; }
    DbSet<DiscountRedemption> DiscountRedemptions { get; }

    // Reviews
    DbSet<Review> Reviews { get; }
    DbSet<ReviewImage> ReviewImages { get; }

    // Favorites
    DbSet<Favorite> Favorites { get; }

    // Notifications
    DbSet<BackInStockSubscription> BackInStockSubscriptions { get; }
    DbSet<EmailOutbox> EmailOutboxes { get; }

    // Content
    DbSet<Page> Pages { get; }
    DbSet<PageTranslation> PageTranslations { get; }
    DbSet<BlogPost> BlogPosts { get; }
    DbSet<BlogPostTranslation> BlogPostTranslations { get; }
    DbSet<GalleryItem> GalleryItems { get; }
    DbSet<GalleryItemTranslation> GalleryItemTranslations { get; }

    // Identity (Consent)
    DbSet<ConsentRecord> ConsentRecords { get; }

    // Audit
    DbSet<AuditLog> AuditLogs { get; }
    DbSet<SiteSetting> SiteSettings { get; }

    DatabaseFacade Database { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
