using FluentValidation;
using Seramik.Domain.Modules.GiftCards;

namespace Seramik.Application.Modules.GiftCards;

public sealed record PurchaseGiftCardRequest(
    decimal Amount,
    string ContactEmail,
    string ContactPhone,
    string RecipientEmail,
    string RecipientName,
    string? Message,
    bool AcceptedDistanceSales,
    bool AcceptedPreInformation,
    string Locale = "tr"
);

public sealed record PurchaseGiftCardResponse(
    Guid OrderId,
    string OrderNumber,
    Guid GiftCardId,
    decimal Amount,
    string Currency
);

public sealed record CheckGiftCardRequest(string Code);

public sealed record GiftCardBalanceDto(
    bool Valid,
    decimal CurrentBalance,
    string Currency,
    string? LastFourChars,
    DateTimeOffset? ExpiresAt
);

public sealed record ValidateDiscountRequest(string Code, decimal Subtotal);

public sealed record DiscountValidationDto(
    bool Valid,
    string Code,
    DiscountType DiscountType,
    decimal Value,
    decimal CalculatedDiscount,
    string? Message
);

public sealed record AdminDiscountDto(
    Guid Id,
    string Code,
    DiscountType DiscountType,
    decimal Value,
    string Currency,
    decimal? MinOrderAmount,
    int? MaxUsageCount,
    int UsageCount,
    DateTimeOffset? ValidFrom,
    DateTimeOffset? ValidUntil,
    bool IsActive,
    DateTimeOffset CreatedAt
);

public sealed record UpsertDiscountRequest(
    string Code,
    DiscountType DiscountType,
    decimal Value,
    decimal? MinOrderAmount,
    int? MaxUsageCount,
    DateTimeOffset? ValidFrom,
    DateTimeOffset? ValidUntil,
    bool IsActive = true
);

public sealed class PurchaseGiftCardRequestValidator : AbstractValidator<PurchaseGiftCardRequest>
{
    public PurchaseGiftCardRequestValidator()
    {
        RuleFor(x => x.Amount).InclusiveBetween(100m, 25000m);
        RuleFor(x => x.ContactEmail).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(x => x.ContactPhone).NotEmpty().MaximumLength(30);
        RuleFor(x => x.RecipientEmail).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(x => x.RecipientName).NotEmpty().MaximumLength(150);
        RuleFor(x => x.Message).MaximumLength(500);
    }
}

public sealed class UpsertDiscountRequestValidator : AbstractValidator<UpsertDiscountRequest>
{
    public UpsertDiscountRequestValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(50);
        RuleFor(x => x.Value).GreaterThan(0m);
        RuleFor(x => x.Value).LessThanOrEqualTo(100m).When(x => x.DiscountType == DiscountType.Percentage);
        RuleFor(x => x.MinOrderAmount).GreaterThanOrEqualTo(0m).When(x => x.MinOrderAmount.HasValue);
        RuleFor(x => x.MaxUsageCount).GreaterThan(0).When(x => x.MaxUsageCount.HasValue);
    }
}

public interface IGiftCardService
{
    string ComputeCodeHash(string rawCode);
    Task<PurchaseGiftCardResponse> PurchaseAsync(Guid? userId, PurchaseGiftCardRequest req, CancellationToken ct = default);
    Task<GiftCardBalanceDto> CheckBalanceAsync(string rawCode, CancellationToken ct = default);
    Task<DiscountValidationDto> ValidateDiscountAsync(string rawCode, decimal subtotal, CancellationToken ct = default);
    Task ActivateOrderGiftCardsAsync(Guid orderId, CancellationToken ct = default);
}
