using System.Globalization;
using Iyzipay;
using Iyzipay.Model;
using Iyzipay.Request;
using Microsoft.Extensions.Configuration;
using Newtonsoft.Json;
using Seramik.Application.Modules.Payments;

namespace Seramik.Infrastructure.Modules.Payments;

public sealed class IyzicoPaymentGateway : IPaymentGateway
{
    private readonly IConfiguration _configuration;

    public IyzicoPaymentGateway(IConfiguration configuration)
    {
        _configuration = configuration;
    }

    public async Task<GatewayInitializeResult> InitializeCheckoutFormAsync(
        GatewayInitializeRequest request,
        CancellationToken ct = default)
    {
        var options = BuildOptions();
        var callbackUrl = !string.IsNullOrWhiteSpace(request.CallbackUrl)
            ? request.CallbackUrl
            : _configuration["Iyzico:CallbackUrl"];

        if (string.IsNullOrWhiteSpace(callbackUrl))
        {
            throw new InvalidOperationException("Iyzico:CallbackUrl yapılandırması eksik.");
        }

        var iyziReq = new CreateCheckoutFormInitializeRequest
        {
            Locale = request.Locale == "en" ? Locale.EN.ToString() : Locale.TR.ToString(),
            ConversationId = request.ConversationId,
            Price = request.Price.ToString("0.00", CultureInfo.InvariantCulture),
            PaidPrice = request.PaidPrice.ToString("0.00", CultureInfo.InvariantCulture),
            Currency = Currency.TRY.ToString(),
            BasketId = request.BasketId,
            PaymentGroup = PaymentGroup.PRODUCT.ToString(),
            CallbackUrl = callbackUrl,
            Buyer = new Buyer
            {
                Id = request.Buyer.Id,
                Name = request.Buyer.Name,
                Surname = request.Buyer.Surname,
                Email = request.Buyer.Email,
                GsmNumber = request.Buyer.GsmNumber,
                // KVKK gereği TC kimlik numarası toplanmaz; iyzico'nun zorunlu alanına yer tutucu gönderilir
                IdentityNumber = "11111111111",
                RegistrationAddress = request.Buyer.Address,
                Ip = request.Buyer.Ip,
                City = request.Buyer.City,
                Country = request.Buyer.Country
            },
            ShippingAddress = new Address
            {
                ContactName = $"{request.Buyer.Name} {request.Buyer.Surname}",
                City = request.Buyer.City,
                Country = request.Buyer.Country,
                Description = request.Buyer.Address
            },
            BillingAddress = new Address
            {
                ContactName = $"{request.Buyer.Name} {request.Buyer.Surname}",
                City = request.Buyer.City,
                Country = request.Buyer.Country,
                Description = request.Buyer.Address
            },
            BasketItems = request.Items.Select(i => new BasketItem
            {
                Id = i.Id,
                Name = i.Name,
                Category1 = i.Category,
                ItemType = BasketItemType.PHYSICAL.ToString(),
                Price = i.Price.ToString("0.00", CultureInfo.InvariantCulture)
            }).ToList()
        };

        var response = await CheckoutFormInitialize.Create(iyziReq, options);
        var raw = JsonConvert.SerializeObject(response);

        var ok = string.Equals(response.Status, Status.SUCCESS.ToString(), StringComparison.OrdinalIgnoreCase);
        return new GatewayInitializeResult(
            ok,
            response.Token,
            response.PaymentPageUrl,
            response.CheckoutFormContent,
            response.ErrorMessage,
            raw);
    }

    public async Task<GatewayRetrieveResult> RetrieveCheckoutFormAsync(
        string token,
        string conversationId,
        CancellationToken ct = default)
    {
        var options = BuildOptions();
        var iyziReq = new RetrieveCheckoutFormRequest
        {
            ConversationId = conversationId,
            Token = token
        };

        var response = await CheckoutForm.Retrieve(iyziReq, options);
        var raw = JsonConvert.SerializeObject(response);

        decimal.TryParse(response.PaidPrice, NumberStyles.Any, CultureInfo.InvariantCulture, out var paidPrice);
        var ok = string.Equals(response.Status, Status.SUCCESS.ToString(), StringComparison.OrdinalIgnoreCase);

        return new GatewayRetrieveResult(
            ok,
            response.PaymentStatus,
            response.PaymentId,
            response.ConversationId,
            paidPrice,
            response.Currency,
            response.ErrorMessage,
            raw);
    }

    public async Task<GatewayRefundResult> RefundAsync(
        GatewayRefundRequest request,
        CancellationToken ct = default)
    {
        var options = BuildOptions();
        var iyziReq = new CreateRefundRequest
        {
            Locale = request.Locale == "en" ? Locale.EN.ToString() : Locale.TR.ToString(),
            ConversationId = request.ConversationId,
            PaymentTransactionId = request.PaymentTransactionId,
            Price = request.Amount.ToString("0.00", CultureInfo.InvariantCulture),
            Currency = Currency.TRY.ToString(),
            Ip = string.IsNullOrWhiteSpace(request.Ip) ? "127.0.0.1" : request.Ip,
            Reason = RefundReason.OTHER.ToString(),
            Description = request.Reason ?? "Randevu / Sipariş İadesi"
        };

        var response = await Refund.Create(iyziReq, options);
        var raw = JsonConvert.SerializeObject(response);
        var ok = string.Equals(response.Status, Status.SUCCESS.ToString(), StringComparison.OrdinalIgnoreCase);

        return new GatewayRefundResult(
            ok,
            response.HostReference ?? response.PaymentId,
            response.ErrorMessage,
            raw);
    }

    private Options BuildOptions()
    {
        var apiKey = _configuration["Iyzico:ApiKey"];
        var secretKey = _configuration["Iyzico:SecretKey"];
        var baseUrl = _configuration["Iyzico:BaseUrl"];

        if (string.IsNullOrWhiteSpace(apiKey) ||
            string.IsNullOrWhiteSpace(secretKey) ||
            string.IsNullOrWhiteSpace(baseUrl))
        {
            throw new InvalidOperationException(
                "iyzico yapılandırma anahtarları (Iyzico:ApiKey, SecretKey, BaseUrl) tanımlanmamış.");
        }

        return new Options
        {
            ApiKey = apiKey,
            SecretKey = secretKey,
            BaseUrl = baseUrl
        };
    }
}
