using Seramik.Domain.Common;

namespace Seramik.Domain.Modules.Orders;

public enum OrderStatus
{
    PendingPayment,
    PaymentFailed,
    Processing,
    InProduction,
    Shipped,
    Delivered,
    Cancelled,
    Refunded
}

public enum ShipmentStatus
{
    Preparing,
    Shipped,
    InTransit,
    Delivered,
    Returned
}

public enum OrderItemKind
{
    Product,
    GiftCard
}

public class Address : BaseEntity, ISoftDelete
{
    public Guid UserId { get; set; }

    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string AddressLine1 { get; set; } = string.Empty;
    public string? AddressLine2 { get; set; }
    public string City { get; set; } = string.Empty;
    public string District { get; set; } = string.Empty;
    public string? PostalCode { get; set; }
    public string Country { get; set; } = "Türkiye";

    public bool IsDefault { get; set; }
    public bool IsDeleted { get; set; }
}

public class Order : BaseEntity, IConcurrentEntity
{
    public Guid? UserId { get; set; }
    public Guid? CustomOrderRequestId { get; set; }

    public string OrderNumber { get; set; } = string.Empty;
    public OrderStatus Status { get; set; } = OrderStatus.PendingPayment;

    // İletişim snapshot alanları (Misafir siparişi için zorunlu)
    public string ContactEmail { get; set; } = string.Empty;
    public string ContactPhone { get; set; } = string.Empty;

    public decimal Subtotal { get; set; }
    public decimal ShippingCost { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal GiftCardAmount { get; set; }
    public decimal TotalAmount { get; set; }
    public string Currency { get; set; } = "TRY";

    public bool IsGiftWrapped { get; set; }
    public string? GiftNote { get; set; }

    // Yasal onay (Mesafeli satış sözleşmesi + Ön bilgilendirme formu)
    public DateTimeOffset? LegalConsentAcceptedAt { get; set; }
    public string? LegalDocumentVersion { get; set; }

    // Teslimat Adresi Snapshot'ı
    public string ShippingFirstName { get; set; } = string.Empty;
    public string ShippingLastName { get; set; } = string.Empty;
    public string ShippingPhone { get; set; } = string.Empty;
    public string ShippingAddressLine1 { get; set; } = string.Empty;
    public string? ShippingAddressLine2 { get; set; }
    public string ShippingCity { get; set; } = string.Empty;
    public string ShippingDistrict { get; set; } = string.Empty;
    public string? ShippingPostalCode { get; set; }
    public string ShippingCountry { get; set; } = "Türkiye";

    // Fatura Adresi Snapshot'ı
    public string BillingFirstName { get; set; } = string.Empty;
    public string BillingLastName { get; set; } = string.Empty;
    public string BillingPhone { get; set; } = string.Empty;
    public string BillingAddressLine1 { get; set; } = string.Empty;
    public string? BillingAddressLine2 { get; set; }
    public string BillingCity { get; set; } = string.Empty;
    public string BillingDistrict { get; set; } = string.Empty;
    public string? BillingPostalCode { get; set; }
    public string BillingCountry { get; set; } = "Türkiye";

    public uint Version { get; set; } // xmin

    public ICollection<OrderItem> Items { get; set; } = new List<OrderItem>();
    public ICollection<OrderStatusHistory> StatusHistory { get; set; } = new List<OrderStatusHistory>();
    public ICollection<Shipment> Shipments { get; set; } = new List<Shipment>();
}

public class OrderItem : BaseEntity
{
    public Guid OrderId { get; set; }
    public Order Order { get; set; } = null!;

    public OrderItemKind ItemKind { get; set; } = OrderItemKind.Product;

    public Guid? ProductId { get; set; }
    public Guid? ProductVariantId { get; set; }
    public Guid? GiftCardId { get; set; }

    // Hediye çeki siparişinde alıcı bilgileri ve mesajı
    public string? GiftCardRecipientEmail { get; set; }
    public string? GiftCardRecipientName { get; set; }
    public string? GiftCardMessage { get; set; }

    // Ürün veya hediye çeki snapshot alanları
    public string ProductNameSnapshot { get; set; } = string.Empty;
    public string? VariantNameSnapshot { get; set; }
    public string? ImageUrlSnapshot { get; set; }
    public decimal UnitPriceSnapshot { get; set; }
    public string Currency { get; set; } = "TRY";
    public int Quantity { get; set; }
    public decimal TotalPrice { get; set; }
}

public class OrderStatusHistory : BaseEntity
{
    public Guid OrderId { get; set; }
    public Order Order { get; set; } = null!;

    public OrderStatus FromStatus { get; set; }
    public OrderStatus ToStatus { get; set; }
    public string? Note { get; set; }
    public Guid? ActorId { get; set; }
}

public class Shipment : BaseEntity
{
    public Guid OrderId { get; set; }
    public Order Order { get; set; } = null!;

    public string CarrierName { get; set; } = string.Empty;
    public string TrackingNumber { get; set; } = string.Empty;
    public string? TrackingUrl { get; set; }
    public ShipmentStatus Status { get; set; } = ShipmentStatus.Preparing;

    public DateTimeOffset? ShippedAt { get; set; }
    public DateTimeOffset? DeliveredAt { get; set; }
}
