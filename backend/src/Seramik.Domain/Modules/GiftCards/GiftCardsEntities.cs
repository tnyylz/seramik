using Seramik.Domain.Common;

namespace Seramik.Domain.Modules.GiftCards;

public enum GiftCardTransactionType
{
    Credit,
    Debit
}

public enum DiscountType
{
    Percentage,
    FixedAmount
}

public class GiftCard : BaseEntity, IConcurrentEntity
{
    public Guid? IssuedToUserId { get; set; }

    public string CodeHash { get; set; } = string.Empty;
    public string LastFourChars { get; set; } = string.Empty;

    public decimal InitialBalance { get; set; }
    public decimal CurrentBalance { get; set; }
    public string Currency { get; set; } = "TRY";

    public bool IsActive { get; set; } = true;
    public DateTimeOffset? ExpiresAt { get; set; }

    public uint Version { get; set; } // xmin

    public ICollection<GiftCardTransaction> Transactions { get; set; } = new List<GiftCardTransaction>();
}

public class GiftCardTransaction : BaseEntity
{
    public Guid GiftCardId { get; set; }
    public GiftCard GiftCard { get; set; } = null!;

    public Guid? OrderId { get; set; }

    public GiftCardTransactionType TransactionType { get; set; }
    public decimal Amount { get; set; }
    public decimal BalanceAfter { get; set; }
}

public class DiscountCode : BaseEntity, IConcurrentEntity
{
    public string Code { get; set; } = string.Empty;
    public DiscountType DiscountType { get; set; }
    public decimal Value { get; set; }
    public string Currency { get; set; } = "TRY";

    public decimal? MinOrderAmount { get; set; }
    public int? MaxUsageCount { get; set; }
    public int UsageCount { get; set; }

    public DateTimeOffset? ValidFrom { get; set; }
    public DateTimeOffset? ValidUntil { get; set; }
    public bool IsActive { get; set; } = true;

    public uint Version { get; set; } // xmin

    public ICollection<DiscountRedemption> Redemptions { get; set; } = new List<DiscountRedemption>();
}

public class DiscountRedemption : BaseEntity
{
    public Guid DiscountCodeId { get; set; }
    public DiscountCode DiscountCode { get; set; } = null!;

    public Guid OrderId { get; set; }
    public Guid? UserId { get; set; }
    public decimal DiscountAmount { get; set; }
}
