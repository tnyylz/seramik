using FluentValidation;
using Seramik.Domain.Modules.Bookings;

namespace Seramik.Application.Modules.Bookings;

public sealed record LocationDto(
    Guid Id,
    string Name,
    string Address,
    string City,
    bool IsActive
);

public sealed record ServiceSummaryDto(
    Guid Id,
    string Slug,
    string Name,
    string? Description,
    Guid? LocationId,
    string? LocationName,
    BookingPaymentMode PaymentMode,
    DepositType? DepositType,
    decimal? DepositAmount,
    decimal Price,
    string Currency,
    int DurationMinutes,
    int DefaultCapacity,
    int CancellationHours,
    bool RequiresApproval
);

public sealed record ServiceSessionDto(
    Guid Id,
    Guid ServiceId,
    Guid? LocationId,
    string? LocationName,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt,
    int Capacity,
    int BookedCount,
    int RemainingCapacity,
    bool IsActive
);

public sealed record ServiceDetailDto(
    Guid Id,
    string Slug,
    string Name,
    string? Description,
    string? MetaTitle,
    string? MetaDescription,
    Guid? LocationId,
    string? LocationName,
    string? LocationAddress,
    string? LocationCity,
    BookingPaymentMode PaymentMode,
    DepositType? DepositType,
    decimal? DepositAmount,
    decimal Price,
    string Currency,
    int DurationMinutes,
    int DefaultCapacity,
    int CancellationHours,
    bool RequiresApproval,
    IReadOnlyList<ServiceSessionDto> UpcomingSessions
);

public sealed record CreateBookingRequest(
    Guid SessionId,
    int PartySize,
    string ContactName,
    string ContactEmail,
    string ContactPhone,
    string? Notes,
    string Locale = "tr"
);

public sealed record BookingDto(
    Guid Id,
    string ReferenceCode,
    Guid SessionId,
    Guid ServiceId,
    string ServiceName,
    string ServiceSlug,
    Guid? LocationId,
    string? LocationName,
    string? LocationAddress,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt,
    int PartySize,
    decimal PriceSnapshot,
    decimal? DepositAmountSnapshot,
    decimal PayableOnlineAmount,
    string Currency,
    BookingPaymentMode PaymentModeSnapshot,
    BookingStatus Status,
    bool DepositPaid,
    bool CanCustomerCancel,
    int CancellationHours,
    string ContactName,
    string ContactEmail,
    string ContactPhone,
    string? Notes,
    DateTimeOffset? ExpiresAt,
    DateTimeOffset? CancelledAt,
    string? CancellationReason,
    DateTimeOffset CreatedAt
);

public sealed record CancelBookingRequest(
    string? Reason,
    string? GuestEmail = null,
    string Locale = "tr"
);

// Admin DTOs
public sealed record UpsertLocationRequest(
    string Name,
    string Address,
    string City,
    bool IsActive = true
);

public sealed record ServiceTranslationInput(
    string Locale,
    string Name,
    string Slug,
    string? Description,
    string? MetaTitle,
    string? MetaDescription
);

public sealed record UpsertServiceRequest(
    Guid? LocationId,
    BookingPaymentMode PaymentMode,
    DepositType? DepositType,
    decimal? DepositAmount,
    decimal Price,
    bool RequiresApproval,
    int CancellationHours,
    int DefaultCapacity,
    int DurationMinutes,
    bool IsActive,
    int SortOrder,
    IReadOnlyList<ServiceTranslationInput> Translations
);

public sealed record AvailabilityRuleDto(
    Guid Id,
    Guid ServiceId,
    DayOfWeek DayOfWeek,
    TimeOnly StartTime,
    TimeOnly EndTime,
    bool IsActive
);

public sealed record AvailabilityExceptionDto(
    Guid Id,
    Guid ServiceId,
    DateOnly ExceptionDate,
    bool IsBlocked,
    TimeOnly? StartTime,
    TimeOnly? EndTime,
    string? Note
);

public sealed record AdminServiceDetailDto(
    Guid Id,
    Guid? LocationId,
    BookingPaymentMode PaymentMode,
    DepositType? DepositType,
    decimal? DepositAmount,
    decimal Price,
    string Currency,
    bool RequiresApproval,
    int CancellationHours,
    int DefaultCapacity,
    int DurationMinutes,
    bool IsActive,
    int SortOrder,
    IReadOnlyList<ServiceTranslationInput> Translations,
    IReadOnlyList<AvailabilityRuleDto> AvailabilityRules,
    IReadOnlyList<AvailabilityExceptionDto> AvailabilityExceptions
);

public sealed record CreateAvailabilityRuleRequest(
    Guid ServiceId,
    DayOfWeek DayOfWeek,
    TimeOnly StartTime,
    TimeOnly EndTime,
    bool IsActive = true
);

public sealed record CreateAvailabilityExceptionRequest(
    Guid ServiceId,
    DateOnly ExceptionDate,
    bool IsBlocked,
    TimeOnly? StartTime,
    TimeOnly? EndTime,
    string? Note
);

public sealed record CreateCustomSessionRequest(
    Guid ServiceId,
    Guid? LocationId,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt,
    int? Capacity
);

public sealed record AdminBookingDecisionRequest(
    string? Reason,
    string Locale = "tr"
);

public sealed record AddBookingNoteRequest(string Note);

public sealed class CreateBookingRequestValidator : AbstractValidator<CreateBookingRequest>
{
    public CreateBookingRequestValidator()
    {
        RuleFor(x => x.SessionId).NotEmpty();
        RuleFor(x => x.PartySize).InclusiveBetween(1, 50);
        RuleFor(x => x.ContactName).NotEmpty().MaximumLength(150);
        RuleFor(x => x.ContactEmail).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(x => x.ContactPhone).NotEmpty().MinimumLength(7).MaximumLength(30);
        RuleFor(x => x.Notes).MaximumLength(500);
    }
}

public sealed class UpsertLocationRequestValidator : AbstractValidator<UpsertLocationRequest>
{
    public UpsertLocationRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(150);
        RuleFor(x => x.Address).NotEmpty().MaximumLength(300);
        RuleFor(x => x.City).NotEmpty().MaximumLength(100);
    }
}

public sealed class UpsertServiceRequestValidator : AbstractValidator<UpsertServiceRequest>
{
    public UpsertServiceRequestValidator()
    {
        RuleFor(x => x.Price).GreaterThanOrEqualTo(0);
        RuleFor(x => x.CancellationHours).GreaterThanOrEqualTo(0);
        RuleFor(x => x.DefaultCapacity).GreaterThan(0);
        RuleFor(x => x.DurationMinutes).GreaterThan(0);
        RuleFor(x => x.Translations).NotEmpty().WithMessage("En az bir dil çevirisi girilmelidir.");
        RuleForEach(x => x.Translations).ChildRules(tr =>
        {
            tr.RuleFor(t => t.Locale).NotEmpty().MaximumLength(10);
            tr.RuleFor(t => t.Name).NotEmpty().MaximumLength(200);
            tr.RuleFor(t => t.Slug).NotEmpty().MaximumLength(200).Matches("^[a-z0-9-]+$");
        });
    }
}

public sealed class CreateAvailabilityRuleRequestValidator : AbstractValidator<CreateAvailabilityRuleRequest>
{
    public CreateAvailabilityRuleRequestValidator()
    {
        RuleFor(x => x.ServiceId).NotEmpty();
        RuleFor(x => x.EndTime).GreaterThan(x => x.StartTime);
    }
}

public sealed class CreateCustomSessionRequestValidator : AbstractValidator<CreateCustomSessionRequest>
{
    public CreateCustomSessionRequestValidator()
    {
        RuleFor(x => x.ServiceId).NotEmpty();
        RuleFor(x => x.EndsAt).GreaterThan(x => x.StartsAt);
        RuleFor(x => x.Capacity).GreaterThan(0).When(x => x.Capacity.HasValue);
    }
}

public interface IBookingService
{
    Task<IReadOnlyList<LocationDto>> GetLocationsAsync(CancellationToken ct = default);
    Task<IReadOnlyList<ServiceSummaryDto>> GetServicesAsync(string locale = "tr", CancellationToken ct = default);
    Task<ServiceDetailDto> GetServiceBySlugAsync(string slug, string locale = "tr", CancellationToken ct = default);
    Task<IReadOnlyList<ServiceSessionDto>> GetSessionsAsync(Guid serviceId, DateTimeOffset? from, DateTimeOffset? to, CancellationToken ct = default);

    Task<BookingDto> CreateBookingAsync(CreateBookingRequest request, Guid? userId, CancellationToken ct = default);
    Task<IReadOnlyList<BookingDto>> GetMyBookingsAsync(Guid userId, string locale = "tr", CancellationToken ct = default);
    Task<BookingDto> GetBookingByReferenceAsync(string referenceCode, Guid? userId, string? guestEmail, string locale = "tr", CancellationToken ct = default);
    Task<BookingDto> CancelBookingByCustomerAsync(string referenceCode, Guid? userId, CancelBookingRequest request, CancellationToken ct = default);
    Task<string> GetBookingIcsAsync(string referenceCode, Guid? userId, string? guestEmail, string locale = "tr", CancellationToken ct = default);

    // Background jobs
    Task<int> GenerateUpcomingSessionsAsync(CancellationToken ct = default);
    Task<int> ExpirePendingBookingsAsync(CancellationToken ct = default);
    Task<int> SendUpcomingRemindersAsync(CancellationToken ct = default);
}

public interface IAdminBookingService
{
    Task<IReadOnlyList<LocationDto>> GetAllLocationsAsync(CancellationToken ct = default);
    Task<LocationDto> CreateLocationAsync(UpsertLocationRequest req, CancellationToken ct = default);
    Task<LocationDto> UpdateLocationAsync(Guid id, UpsertLocationRequest req, CancellationToken ct = default);
    Task DeleteLocationAsync(Guid id, CancellationToken ct = default);

    Task<IReadOnlyList<AdminServiceDetailDto>> GetAllServicesAdminAsync(CancellationToken ct = default);
    Task<AdminServiceDetailDto> CreateServiceAsync(UpsertServiceRequest req, CancellationToken ct = default);
    Task<AdminServiceDetailDto> UpdateServiceAsync(Guid id, UpsertServiceRequest req, CancellationToken ct = default);
    Task DeleteServiceAsync(Guid id, CancellationToken ct = default);

    Task<AvailabilityRuleDto> CreateRuleAsync(CreateAvailabilityRuleRequest req, CancellationToken ct = default);
    Task DeleteRuleAsync(Guid ruleId, CancellationToken ct = default);
    Task<AvailabilityExceptionDto> CreateExceptionAsync(CreateAvailabilityExceptionRequest req, CancellationToken ct = default);
    Task DeleteExceptionAsync(Guid exceptionId, CancellationToken ct = default);

    Task<IReadOnlyList<ServiceSessionDto>> GetSessionsAdminAsync(Guid? serviceId, DateTimeOffset? from, DateTimeOffset? to, CancellationToken ct = default);
    Task<ServiceSessionDto> CreateCustomSessionAsync(CreateCustomSessionRequest req, CancellationToken ct = default);
    Task CancelSessionAsync(Guid sessionId, string? reason, Guid actorId, CancellationToken ct = default);
    Task<IReadOnlyList<BookingDto>> GetSessionBookingsAsync(Guid sessionId, CancellationToken ct = default);

    Task<IReadOnlyList<BookingDto>> GetBookingsAdminAsync(BookingStatus? status, Guid? serviceId, DateTimeOffset? from = null, DateTimeOffset? to = null, CancellationToken ct = default);
    Task<BookingDto> AddBookingNoteAsync(Guid bookingId, string note, CancellationToken ct = default);
    Task<BookingDto> ApproveBookingAsync(Guid bookingId, Guid actorId, string locale = "tr", CancellationToken ct = default);
    Task<BookingDto> RejectBookingAsync(Guid bookingId, string? reason, Guid actorId, string locale = "tr", CancellationToken ct = default);
    Task<BookingDto> CancelBookingByAdminAsync(Guid bookingId, string? reason, Guid actorId, string locale = "tr", CancellationToken ct = default);
    Task<BookingDto> MarkNoShowAsync(Guid bookingId, Guid actorId, CancellationToken ct = default);
    Task<BookingDto> MarkCompletedAsync(Guid bookingId, Guid actorId, CancellationToken ct = default);
}
