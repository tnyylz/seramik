using FluentValidation;

namespace Seramik.Application.Modules.Payments;

public sealed record GatewayBuyerInfo(
    string Id,
    string Name,
    string Surname,
    string Email,
    string GsmNumber,
    string City,
    string Country,
    string Address,
    string Ip
);

public sealed record GatewayBasketItem(
    string Id,
    string Name,
    string Category,
    decimal Price
);

public sealed record GatewayInitializeRequest(
    string ConversationId,
    decimal Price,
    decimal PaidPrice,
    string Currency,
    string BasketId,
    string CallbackUrl,
    string Locale,
    GatewayBuyerInfo Buyer,
    IReadOnlyList<GatewayBasketItem> Items
);

public sealed record GatewayInitializeResult(
    bool Succeeded,
    string? Token,
    string? PaymentPageUrl,
    string? CheckoutFormContent,
    string? ErrorMessage,
    string RawResponse
);

public sealed record GatewayRetrieveResult(
    bool Succeeded,
    string? PaymentStatus,
    string? IyzicoPaymentId,
    string? ConversationId,
    decimal PaidPrice,
    string? Currency,
    string? ErrorMessage,
    string RawResponse
);

public sealed record GatewayRefundRequest(
    string ConversationId,
    string PaymentTransactionId,
    decimal Amount,
    string Currency,
    string Ip,
    string? Reason = null,
    string Locale = "tr"
);

public sealed record GatewayRefundResult(
    bool Succeeded,
    string? RefundReference,
    string? ErrorMessage,
    string RawResponse
);

public interface IPaymentGateway
{
    Task<GatewayInitializeResult> InitializeCheckoutFormAsync(
        GatewayInitializeRequest request,
        CancellationToken ct = default);

    Task<GatewayRetrieveResult> RetrieveCheckoutFormAsync(
        string token,
        string conversationId,
        CancellationToken ct = default);

    Task<GatewayRefundResult> RefundAsync(
        GatewayRefundRequest request,
        CancellationToken ct = default);
}

public sealed record InitializeIyzicoRequest(
    string? OrderNumber,
    string? GuestEmail,
    string Locale = "tr",
    string? BookingReferenceCode = null
);

public sealed record InitializeIyzicoResponse(
    string ReferenceNumber,
    string Token,
    string PaymentPageUrl
);

public sealed record PaymentCallbackResult(
    bool Paid,
    string TargetType,
    string ReferenceNumber,
    string Locale
);

public sealed class InitializeIyzicoRequestValidator : AbstractValidator<InitializeIyzicoRequest>
{
    public InitializeIyzicoRequestValidator()
    {
        RuleFor(x => x)
            .Must(x => !string.IsNullOrWhiteSpace(x.OrderNumber) ^ !string.IsNullOrWhiteSpace(x.BookingReferenceCode))
            .WithMessage("Sipariş numarası veya randevu referans kodundan yalnızca biri gönderilmelidir.");
        RuleFor(x => x.OrderNumber).MaximumLength(50);
        RuleFor(x => x.BookingReferenceCode).MaximumLength(50);
    }
}

public interface IPaymentService
{
    Task<InitializeIyzicoResponse> InitializeIyzicoAsync(
        InitializeIyzicoRequest request,
        Guid? userId,
        string? remoteIp,
        CancellationToken ct = default);

    Task<PaymentCallbackResult> HandleIyzicoCallbackAsync(
        string token,
        string? remoteIp,
        CancellationToken ct = default);

    Task ReconcilePendingPaymentsAsync(CancellationToken ct = default);
}
