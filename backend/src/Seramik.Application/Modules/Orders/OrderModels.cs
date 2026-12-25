using FluentValidation;
using Seramik.Domain.Modules.Orders;

namespace Seramik.Application.Modules.Orders;

public sealed record AddressDto(
    Guid Id,
    string FirstName,
    string LastName,
    string Phone,
    string AddressLine1,
    string? AddressLine2,
    string City,
    string District,
    string? PostalCode,
    string Country,
    bool IsDefault
);

public sealed record UpsertAddressRequest(
    string FirstName,
    string LastName,
    string Phone,
    string AddressLine1,
    string? AddressLine2,
    string City,
    string District,
    string? PostalCode,
    bool IsDefault
);

public sealed record AddressSnapshotInput(
    string FirstName,
    string LastName,
    string Phone,
    string AddressLine1,
    string? AddressLine2,
    string City,
    string District,
    string? PostalCode
);

public sealed record CheckoutRequest(
    string ContactEmail,
    string ContactPhone,
    Guid? ShippingAddressId,
    AddressSnapshotInput? ShippingAddress,
    bool BillingSameAsShipping,
    AddressSnapshotInput? BillingAddress,
    bool IsGiftWrapped,
    string? GiftNote,
    bool AcceptedDistanceSales,
    bool AcceptedPreInformation,
    string Locale = "tr",
    string? DiscountCode = null,
    string? GiftCardCode = null
);

public sealed record OrderItemDto(
    Guid Id,
    string ProductName,
    string? VariantName,
    string? ImageUrl,
    decimal UnitPrice,
    int Quantity,
    decimal TotalPrice,
    string Currency
);

public sealed record OrderSummaryDto(
    Guid Id,
    string OrderNumber,
    OrderStatus Status,
    decimal Subtotal,
    decimal ShippingCost,
    decimal TotalAmount,
    string Currency,
    DateTimeOffset CreatedAt
);

public sealed record OrderDetailDto(
    Guid Id,
    string OrderNumber,
    OrderStatus Status,
    string ContactEmail,
    string ContactPhone,
    decimal Subtotal,
    decimal ShippingCost,
    decimal DiscountAmount,
    decimal GiftCardAmount,
    decimal TotalAmount,
    string Currency,
    bool IsGiftWrapped,
    string? GiftNote,
    DateTimeOffset? LegalConsentAcceptedAt,
    string? LegalDocumentVersion,
    AddressSnapshotInput ShippingAddress,
    AddressSnapshotInput BillingAddress,
    IReadOnlyList<OrderItemDto> Items,
    DateTimeOffset CreatedAt
);

public sealed class UpsertAddressRequestValidator : AbstractValidator<UpsertAddressRequest>
{
    public UpsertAddressRequestValidator()
    {
        RuleFor(x => x.FirstName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.LastName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Phone).NotEmpty().MaximumLength(30);
        RuleFor(x => x.AddressLine1).NotEmpty().MaximumLength(300);
        RuleFor(x => x.AddressLine2).MaximumLength(300);
        RuleFor(x => x.City).NotEmpty().MaximumLength(100);
        RuleFor(x => x.District).NotEmpty().MaximumLength(100);
        RuleFor(x => x.PostalCode).MaximumLength(20);
    }
}

public sealed class AddressSnapshotInputValidator : AbstractValidator<AddressSnapshotInput>
{
    public AddressSnapshotInputValidator()
    {
        RuleFor(x => x.FirstName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.LastName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Phone).NotEmpty().MaximumLength(30);
        RuleFor(x => x.AddressLine1).NotEmpty().MaximumLength(300);
        RuleFor(x => x.City).NotEmpty().MaximumLength(100);
        RuleFor(x => x.District).NotEmpty().MaximumLength(100);
    }
}

public sealed class CheckoutRequestValidator : AbstractValidator<CheckoutRequest>
{
    public CheckoutRequestValidator()
    {
        RuleFor(x => x.ContactEmail).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(x => x.ContactPhone).NotEmpty().MaximumLength(30);
        RuleFor(x => x.GiftNote).MaximumLength(500);
        RuleFor(x => x.AcceptedDistanceSales).Equal(true)
            .WithMessage("Mesafeli satış sözleşmesi onayı zorunludur.");
        RuleFor(x => x.AcceptedPreInformation).Equal(true)
            .WithMessage("Ön bilgilendirme formu onayı zorunludur.");
        RuleFor(x => x)
            .Must(x => x.ShippingAddressId.HasValue || x.ShippingAddress is not null)
            .WithMessage("Teslimat adresi zorunludur.");
        RuleFor(x => x.ShippingAddress!).SetValidator(new AddressSnapshotInputValidator())
            .When(x => x.ShippingAddress is not null);
        RuleFor(x => x.BillingAddress!).SetValidator(new AddressSnapshotInputValidator())
            .When(x => !x.BillingSameAsShipping && x.BillingAddress is not null);
    }
}

public interface IAddressService
{
    Task<IReadOnlyList<AddressDto>> GetMyAddressesAsync(Guid userId, CancellationToken ct = default);
    Task<Guid> CreateAddressAsync(Guid userId, UpsertAddressRequest request, CancellationToken ct = default);
    Task UpdateAddressAsync(Guid userId, Guid addressId, UpsertAddressRequest request, CancellationToken ct = default);
    Task DeleteAddressAsync(Guid userId, Guid addressId, CancellationToken ct = default);
}

public sealed record RequestOrderRefundRequest(string Reason, string? GuestEmail = null);

public sealed class RequestOrderRefundRequestValidator : AbstractValidator<RequestOrderRefundRequest>
{
    public RequestOrderRefundRequestValidator()
    {
        RuleFor(x => x.Reason).NotEmpty().MinimumLength(5).MaximumLength(500);
        RuleFor(x => x.GuestEmail).EmailAddress().When(x => !string.IsNullOrWhiteSpace(x.GuestEmail));
    }
}

public interface IOrderService
{
    Task<OrderDetailDto> CheckoutAsync(Guid? userId, string? guestToken, CheckoutRequest request, string? remoteIp, string? userAgent, CancellationToken ct = default);
    Task<IReadOnlyList<OrderSummaryDto>> GetMyOrdersAsync(Guid userId, CancellationToken ct = default);
    Task<OrderDetailDto?> GetOrderByNumberAsync(string orderNumber, Guid? userId, string? guestEmail, CancellationToken ct = default);
    Task CancelPendingOrderAsync(string orderNumber, Guid? userId, string? guestEmail, CancellationToken ct = default);
    Task<Guid> RequestRefundAsync(string orderNumber, Guid? userId, RequestOrderRefundRequest request, CancellationToken ct = default);
}
