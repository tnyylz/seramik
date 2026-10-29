using Seramik.Domain.Common;

namespace Seramik.Domain.Modules.Bookings;

public enum BookingPaymentMode
{
    Full,
    Deposit,
    None
}

public enum DepositType
{
    Fixed,
    Percentage
}

public enum BookingStatus
{
    PendingPayment,
    PendingApproval,
    Confirmed,
    CancelledByUser,
    CancelledByAdmin,
    NoShow,
    Completed
}

public class Location : BaseEntity
{
    public string Name { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public string City { get; set; } = "İstanbul";
    public bool IsActive { get; set; } = true;

    public ICollection<Service> Services { get; set; } = new List<Service>();
    public ICollection<Session> Sessions { get; set; } = new List<Session>();
}

public class Service : BaseEntity, ISoftDelete
{
    public Guid LocationId { get; set; }
    public Location Location { get; set; } = null!;

    public BookingPaymentMode PaymentMode { get; set; } = BookingPaymentMode.Full;
    public DepositType? DepositType { get; set; }
    public decimal? DepositAmount { get; set; }
    public decimal Price { get; set; }
    public string Currency { get; set; } = "TRY";

    public bool RequiresApproval { get; set; }
    public int CancellationHours { get; set; } = 24;
    public int DefaultCapacity { get; set; } = 1;
    public int DurationMinutes { get; set; } = 60;

    public bool IsActive { get; set; } = true;
    public int SortOrder { get; set; }
    public bool IsDeleted { get; set; }

    public ICollection<ServiceTranslation> Translations { get; set; } = new List<ServiceTranslation>();
    public ICollection<AvailabilityRule> AvailabilityRules { get; set; } = new List<AvailabilityRule>();
    public ICollection<AvailabilityException> AvailabilityExceptions { get; set; } = new List<AvailabilityException>();
    public ICollection<Session> Sessions { get; set; } = new List<Session>();
}

public class ServiceTranslation : BaseEntity
{
    public Guid ServiceId { get; set; }
    public Service Service { get; set; } = null!;

    public string Locale { get; set; } = "tr";
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? MetaTitle { get; set; }
}

public class AvailabilityRule : BaseEntity
{
    public Guid ServiceId { get; set; }
    public Service Service { get; set; } = null!;

    public DayOfWeek DayOfWeek { get; set; }
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }
    public bool IsActive { get; set; } = true;
}

public class AvailabilityException : BaseEntity
{
    public Guid ServiceId { get; set; }
    public Service Service { get; set; } = null!;

    public DateOnly ExceptionDate { get; set; }
    public bool IsBlocked { get; set; } = true;
    public TimeOnly? StartTime { get; set; }
    public TimeOnly? EndTime { get; set; }
    public string? Note { get; set; }
}

public class Session : BaseEntity, IConcurrentEntity
{
    public Guid ServiceId { get; set; }
    public Service Service { get; set; } = null!;

    public Guid LocationId { get; set; }
    public Location Location { get; set; } = null!;

    public DateTimeOffset StartsAt { get; set; }
    public DateTimeOffset EndsAt { get; set; }

    public int Capacity { get; set; }
    public int BookedCount { get; set; }
    public bool IsActive { get; set; } = true;

    public uint Version { get; set; } // xmin

    public ICollection<Booking> Bookings { get; set; } = new List<Booking>();
}

public class Booking : BaseEntity, IConcurrentEntity
{
    public Guid SessionId { get; set; }
    public Session Session { get; set; } = null!;

    public Guid? UserId { get; set; }
    public Guid? PaymentId { get; set; }

    public string? GuestEmail { get; set; }
    public string? GuestName { get; set; }
    public string? GuestPhone { get; set; }

    public int PartySize { get; set; } = 1;
    public BookingStatus Status { get; set; } = BookingStatus.PendingPayment;
    public bool DepositPaid { get; set; }
    public string? Notes { get; set; }

    public DateTimeOffset? CancelledAt { get; set; }
    public string? CancellationReason { get; set; }

    public uint Version { get; set; } // xmin
}
