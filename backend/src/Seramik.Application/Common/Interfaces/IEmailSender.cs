namespace Seramik.Application.Common.Interfaces;

/// <summary>
/// E-posta gönderim soyutlaması.
/// Uygulama fazları:
///   Phase 0-3 → File sağlayıcı: e-postalar .dev-mail/ klasörüne HTML olarak yazılır
///   Production → MailKit/SMTP (Brevo veya benzer ücretsiz katmanlı sağlayıcı)
///
/// Önemli: E-postalar doğrudan istek içinde gönderilmez.
/// OutboxEmailMessage tablosuna yazılır; BackgroundService teslim eder ve başarısızları yeniden dener.
/// </summary>
public interface IEmailSender
{
    Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default);
}

/// <summary>Gönderilecek e-posta mesajı.</summary>
/// <param name="To">Alıcı e-posta adresi</param>
/// <param name="Subject">Konu satırı</param>
/// <param name="HtmlBody">HTML gövde (zorunlu)</param>
/// <param name="PlainTextBody">Düz metin yedek (opsiyonel; istemcilerde gösterilir)</param>
/// <param name="Locale">Dil kodu: 'tr' veya 'en' — şablon dili için kullanılır</param>
public sealed record EmailMessage(
    string To,
    string Subject,
    string HtmlBody,
    string? PlainTextBody = null,
    string Locale = "tr",
    string? CalendarIcs = null,
    string? CalendarFileName = null
);
