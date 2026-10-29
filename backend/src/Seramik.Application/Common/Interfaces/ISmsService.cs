namespace Seramik.Application.Common.Interfaces;

/// <summary>
/// SMS gönderim soyutlaması.
/// KAPSAM DIŞI: İlk sürümde uygulanmaz.
/// Arayüz ilerideki entegrasyon için hazır tutulur (ör. Netgsm, iletimerkezi).
/// </summary>
public interface ISmsService
{
    /// <param name="phoneNumber">Alıcı telefon numarası (uluslararası format: +90...)</param>
    /// <param name="message">Mesaj içeriği</param>
    Task SendAsync(
        string phoneNumber,
        string message,
        CancellationToken cancellationToken = default);
}
