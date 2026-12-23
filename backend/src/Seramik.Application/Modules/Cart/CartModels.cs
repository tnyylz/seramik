using FluentValidation;
using Seramik.Domain.Modules.Catalog;

namespace Seramik.Application.Modules.Cart;

public sealed record CartItemDto(
    Guid Id,
    Guid ProductId,
    Guid? ProductVariantId,
    string ProductName,
    string ProductSlug,
    string? VariantName,
    string? ImageUrl,
    ProductType ProductType,
    bool PreOrderEnabled,
    int? EstimatedProductionDays,
    int Quantity,
    decimal UnitPriceSnapshot,
    decimal CurrentUnitPrice,
    bool PriceChanged,
    string Currency,
    DateTimeOffset? ReservationExpiresAt
);

public sealed record CartDto(
    Guid Id,
    IReadOnlyList<CartItemDto> Items,
    decimal Subtotal,
    decimal ShippingCost,
    decimal FreeShippingThreshold,
    decimal Total,
    string Currency,
    DateTimeOffset? EarliestReservationExpiresAt
);

public sealed record AddCartItemRequest(
    Guid ProductId,
    Guid? ProductVariantId,
    int Quantity = 1
);

public sealed record UpdateCartItemRequest(
    int Quantity
);

public sealed class AddCartItemRequestValidator : AbstractValidator<AddCartItemRequest>
{
    public AddCartItemRequestValidator()
    {
        RuleFor(x => x.ProductId).NotEmpty();
        RuleFor(x => x.Quantity).GreaterThan(0).LessThanOrEqualTo(50);
    }
}

public sealed class UpdateCartItemRequestValidator : AbstractValidator<UpdateCartItemRequest>
{
    public UpdateCartItemRequestValidator()
    {
        RuleFor(x => x.Quantity).GreaterThan(0).LessThanOrEqualTo(50);
    }
}

public interface ICartService
{
    Task<CartDto> GetCartAsync(Guid? userId, string? guestToken, string locale = "tr", CancellationToken ct = default);
    Task<CartDto> AddItemAsync(Guid? userId, string? guestToken, AddCartItemRequest request, string locale = "tr", CancellationToken ct = default);
    Task<CartDto> UpdateItemQuantityAsync(Guid? userId, string? guestToken, Guid cartItemId, int quantity, string locale = "tr", CancellationToken ct = default);
    Task<CartDto> RemoveItemAsync(Guid? userId, string? guestToken, Guid cartItemId, string locale = "tr", CancellationToken ct = default);
    Task MergeGuestCartAsync(string guestToken, Guid userId, CancellationToken ct = default);
}
