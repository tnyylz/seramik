using Seramik.Domain.Common;

namespace Seramik.Domain.Modules.Cart;

public class Cart : BaseEntity
{
    public Guid? UserId { get; set; }
    public string? GuestToken { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }

    public ICollection<CartItem> Items { get; set; } = new List<CartItem>();
}

public class CartItem : BaseEntity
{
    public Guid CartId { get; set; }
    public Cart Cart { get; set; } = null!;

    public Guid ProductId { get; set; }
    public Guid? ProductVariantId { get; set; }

    public int Quantity { get; set; }
    public decimal UnitPriceSnapshot { get; set; }
    public string Currency { get; set; } = "TRY";
}
