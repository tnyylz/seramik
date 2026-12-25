using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Seramik.Application.Common.Interfaces;
using Seramik.Application.Modules.GiftCards;
using Seramik.Domain.Modules.GiftCards;
using Seramik.Domain.Modules.Notifications;
using Seramik.Domain.Modules.Orders;

namespace Seramik.Infrastructure.Modules.GiftCards;

public sealed class GiftCardService : IGiftCardService
{
    private const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
    private readonly IAppDbContext _db;
    private readonly IDataProtector _protector;
    private readonly byte[] _hmacSecret;

    public GiftCardService(
        IAppDbContext db,
        IDataProtectionProvider dataProtectionProvider,
        IConfiguration configuration)
    {
        _db = db;
        _protector = dataProtectionProvider.CreateProtector("GiftCard.PlainCode.v1");
        var secretStr = configuration["GiftCard:HmacSecret"] ?? "seramik-dev-giftcard-hmac-key-2026";
        _hmacSecret = Encoding.UTF8.GetBytes(secretStr);
    }

    public string ComputeCodeHash(string rawCode)
    {
        var normalized = (rawCode ?? string.Empty).Trim().ToUpperInvariant().Replace("-", string.Empty);
        using var hmac = new HMACSHA256(_hmacSecret);
        var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(normalized));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private static string GeneratePlainCode()
    {
        Span<char> chars = stackalloc char[12];
        for (var i = 0; i < 12; i++)
        {
            chars[i] = Alphabet[RandomNumberGenerator.GetInt32(Alphabet.Length)];
        }
        return $"SRM-{new string(chars[..4])}-{new string(chars[4..8])}-{new string(chars[8..12])}";
    }

    public async Task<PurchaseGiftCardResponse> PurchaseAsync(
        Guid? userId,
        PurchaseGiftCardRequest req,
        CancellationToken ct = default)
    {
        if (!req.AcceptedDistanceSales || !req.AcceptedPreInformation)
        {
            throw new InvalidOperationException("Mesafeli satış sözleşmesi ve ön bilgilendirme formu onayı zorunludur.");
        }

        var now = DateTimeOffset.UtcNow;
        var plainCode = GeneratePlainCode();
        var codeHash = ComputeCodeHash(plainCode);
        var lastFour = plainCode[^4..];

        var orderNumber = $"SRM-{now.Year}-GC{RandomNumberGenerator.GetInt32(100000, 999999)}";
        var order = new Order
        {
            UserId = userId,
            OrderNumber = orderNumber,
            Status = OrderStatus.PendingPayment,
            ContactEmail = req.ContactEmail.Trim(),
            ContactPhone = req.ContactPhone.Trim(),
            Subtotal = req.Amount,
            ShippingCost = 0m,
            DiscountAmount = 0m,
            GiftCardAmount = 0m,
            TotalAmount = req.Amount,
            Currency = "TRY",
            LegalConsentAcceptedAt = now,
            LegalDocumentVersion = "2026.1",
            ShippingFirstName = req.RecipientName.Trim(),
            ShippingLastName = "Hediye Çeki",
            ShippingPhone = req.ContactPhone.Trim(),
            ShippingAddressLine1 = "Dijital Teslimat",
            ShippingCity = "İstanbul",
            ShippingDistrict = "Dijital",
            BillingFirstName = req.RecipientName.Trim(),
            BillingLastName = "Hediye Çeki",
            BillingPhone = req.ContactPhone.Trim(),
            BillingAddressLine1 = "Dijital Teslimat",
            BillingCity = "İstanbul",
            BillingDistrict = "Dijital"
        };

        var giftCard = new GiftCard
        {
            IssuedToUserId = userId,
            OrderId = order.Id,
            CodeHash = codeHash,
            LastFourChars = lastFour,
            HmacKeyVersion = 1,
            InitialBalance = req.Amount,
            CurrentBalance = req.Amount,
            Currency = "TRY",
            Status = GiftCardStatus.PendingActivation,
            IsActive = true,
            ExpiresAt = now.AddYears(1),
            RecipientEmail = req.RecipientEmail.Trim(),
            RecipientName = req.RecipientName.Trim(),
            Message = req.Message?.Trim()
        };

        order.Items.Add(new OrderItem
        {
            ItemKind = OrderItemKind.GiftCard,
            GiftCardId = giftCard.Id,
            GiftCardRecipientEmail = giftCard.RecipientEmail,
            GiftCardRecipientName = giftCard.RecipientName,
            GiftCardMessage = giftCard.Message,
            ProductNameSnapshot = $"Toprak & Sır Hediye Çeki ({req.Amount:N0} TRY)",
            UnitPriceSnapshot = req.Amount,
            Currency = "TRY",
            Quantity = 1,
            TotalPrice = req.Amount
        });

        order.StatusHistory.Add(new OrderStatusHistory
        {
            FromStatus = OrderStatus.PendingPayment,
            ToStatus = OrderStatus.PendingPayment,
            Note = "Hediye çeki siparişi oluşturuldu",
            ActorId = userId
        });

        // Şifreli kodu ödeme onayına kadar Cancelled (beklemede) outbox kaydında sakla
        _db.EmailOutboxes.Add(new EmailOutbox
        {
            ToAddress = giftCard.RecipientEmail!,
            Subject = $"PENDING_GC:{giftCard.Id}",
            HtmlBody = string.Empty,
            SensitivePayloadProtected = _protector.Protect(plainCode),
            Status = OutboxStatus.Cancelled
        });

        _db.Orders.Add(order);
        _db.GiftCards.Add(giftCard);
        await _db.SaveChangesAsync(ct);

        return new PurchaseGiftCardResponse(order.Id, order.OrderNumber, giftCard.Id, req.Amount, "TRY");
    }

    public async Task<GiftCardBalanceDto> CheckBalanceAsync(string rawCode, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(rawCode))
        {
            return new GiftCardBalanceDto(false, 0m, "TRY", null, null);
        }

        var hash = ComputeCodeHash(rawCode);
        var now = DateTimeOffset.UtcNow;
        var card = await _db.GiftCards.AsNoTracking()
            .FirstOrDefaultAsync(g => g.CodeHash == hash, ct);

        if (card is null || !card.IsActive || card.Status != GiftCardStatus.Active ||
            (card.ExpiresAt.HasValue && card.ExpiresAt.Value < now) || card.CurrentBalance <= 0m)
        {
            return new GiftCardBalanceDto(false, 0m, "TRY", null, null);
        }

        return new GiftCardBalanceDto(true, card.CurrentBalance, card.Currency, card.LastFourChars, card.ExpiresAt);
    }

    public async Task<DiscountValidationDto> ValidateDiscountAsync(string rawCode, decimal subtotal, CancellationToken ct = default)
    {
        var code = (rawCode ?? string.Empty).Trim().ToUpperInvariant();
        if (string.IsNullOrEmpty(code))
        {
            return new DiscountValidationDto(false, "", DiscountType.FixedAmount, 0m, 0m, "İndirim kodu boş olamaz.");
        }

        var now = DateTimeOffset.UtcNow;
        var discount = await _db.DiscountCodes.AsNoTracking()
            .FirstOrDefaultAsync(d => d.Code == code, ct);

        if (discount is null || !discount.IsActive)
            return new DiscountValidationDto(false, code, DiscountType.FixedAmount, 0m, 0m, "Geçersiz veya pasif indirim kodu.");

        if (discount.ValidFrom.HasValue && discount.ValidFrom.Value > now)
            return new DiscountValidationDto(false, code, discount.DiscountType, discount.Value, 0m, "İndirim kodu henüz aktif değil.");

        if (discount.ValidUntil.HasValue && discount.ValidUntil.Value < now)
            return new DiscountValidationDto(false, code, discount.DiscountType, discount.Value, 0m, "İndirim kodunun süresi dolmuş.");

        if (discount.MaxUsageCount.HasValue && discount.UsageCount >= discount.MaxUsageCount.Value)
            return new DiscountValidationDto(false, code, discount.DiscountType, discount.Value, 0m, "İndirim kodu kullanım limitine ulaşmış.");

        if (discount.MinOrderAmount.HasValue && subtotal < discount.MinOrderAmount.Value)
            return new DiscountValidationDto(false, code, discount.DiscountType, discount.Value, 0m, $"Minimum sipariş tutarı {discount.MinOrderAmount.Value:N2} TRY olmalıdır.");

        var amount = discount.DiscountType == DiscountType.Percentage
            ? Math.Round(subtotal * discount.Value / 100m, 2)
            : Math.Min(subtotal, discount.Value);

        return new DiscountValidationDto(true, discount.Code, discount.DiscountType, discount.Value, amount, "İndirim kodu geçerli.");
    }

    public async Task ActivateOrderGiftCardsAsync(Guid orderId, CancellationToken ct = default)
    {
        var cards = await _db.GiftCards
            .Where(g => g.OrderId == orderId && g.Status == GiftCardStatus.PendingActivation)
            .ToListAsync(ct);

        if (cards.Count == 0) return;

        foreach (var card in cards)
        {
            card.Status = GiftCardStatus.Active;
            _db.GiftCardTransactions.Add(new GiftCardTransaction
            {
                GiftCardId = card.Id,
                OrderId = orderId,
                TransactionType = GiftCardTransactionType.Credit,
                Amount = card.InitialBalance,
                BalanceAfter = card.CurrentBalance
            });

            var pendingSubject = $"PENDING_GC:{card.Id}";
            var outbox = await _db.EmailOutboxes
                .FirstOrDefaultAsync(e => e.Subject == pendingSubject && e.Status == OutboxStatus.Cancelled, ct);

            if (outbox is not null && !string.IsNullOrEmpty(outbox.SensitivePayloadProtected))
            {
                var plainCode = _protector.Unprotect(outbox.SensitivePayloadProtected);
                var safeName = System.Net.WebUtility.HtmlEncode(card.RecipientName ?? string.Empty);
                var safeMessage = string.IsNullOrWhiteSpace(card.Message)
                    ? string.Empty
                    : System.Net.WebUtility.HtmlEncode(card.Message);
                outbox.Subject = "Toprak & Sır Hediye Çekiniz Hazır!";
                outbox.HtmlBody = $"<p>Merhaba {safeName},</p>" +
                                  $"<p>Sizin için <strong>{card.InitialBalance:N2} {card.Currency}</strong> değerinde bir hediye çeki oluşturuldu.</p>" +
                                  $"<p>Hediye Çeki Kodunuz: <strong style=\"font-size:18px;letter-spacing:2px;\">{plainCode}</strong></p>" +
                                  (string.IsNullOrEmpty(safeMessage) ? "" : $"<p>Not: <em>{safeMessage}</em></p>") +
                                  "<p>Toprak &amp; Sır</p>";
                outbox.PlainTextBody = $"Hediye Çeki Kodunuz: {plainCode} ({card.InitialBalance:N2} {card.Currency})";
                outbox.SensitivePayloadProtected = null;
                outbox.Status = OutboxStatus.Pending;
            }
        }
    }
}
