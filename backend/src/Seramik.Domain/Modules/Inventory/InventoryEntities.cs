using Seramik.Domain.Common;

namespace Seramik.Domain.Modules.Inventory;

public enum StockReservationStatus
{
    Active,
    Expired,
    Consumed,
    Released
}

public enum StockMovementType
{
    Received,
    Sale,
    Return,
    Adjustment,
    Reserved,
    Released
}

public class StockItem : BaseEntity, IConcurrentEntity
{
    public Guid? ProductId { get; set; }
    public Guid? ProductVariantId { get; set; }

    public int QuantityOnHand { get; set; }
    public int QuantityReserved { get; set; }

    public uint Version { get; set; } // xmin optimistic concurrency

    public ICollection<StockReservation> Reservations { get; set; } = new List<StockReservation>();
    public ICollection<StockMovement> Movements { get; set; } = new List<StockMovement>();
}

public class StockReservation : BaseEntity, IConcurrentEntity
{
    public Guid StockItemId { get; set; }
    public StockItem StockItem { get; set; } = null!;

    public Guid? CartId { get; set; }
    public Guid? OrderId { get; set; }

    public int Quantity { get; set; }
    public bool IsExclusive { get; set; } // Tekil ürünler için true; eşzamanlı ikinci aktif rezervasyonu DB seviyesinde engeller
    public StockReservationStatus Status { get; set; } = StockReservationStatus.Active;
    public DateTimeOffset ExpiresAt { get; set; }

    public uint Version { get; set; } // xmin optimistic concurrency
}

public class StockMovement : BaseEntity
{
    public Guid StockItemId { get; set; }
    public StockItem StockItem { get; set; } = null!;

    public StockMovementType MovementType { get; set; }
    public int Quantity { get; set; }

    public Guid? ReferenceId { get; set; }
    public string? ReferenceType { get; set; } // ör. "Order", "Adjustment"
    public string? Note { get; set; }
    public Guid? ActorId { get; set; }
}
