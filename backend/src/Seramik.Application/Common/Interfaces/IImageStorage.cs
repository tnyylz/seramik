namespace Seramik.Application.Common.Interfaces;

/// <summary>
/// Görsel depolama soyutlaması.
/// Uygulama: ImagDiskStorage (uploads/ diskinde, SkiaSharp ile WebP üretir)
/// İleride: Cloudflare R2 / S3 uyumlu depolama — yalnızca bu arayüzü uygulayan
///          yeni bir sınıf yazmak yeterli; uygulama kodu değişmez.
///
/// Güvenlik kuralları (uygulayan sınıfta zorunlu):
///   - Magic bytes ile içerik doğrulama (JPEG, PNG, WebP)
///   - Boyut limiti ve piksel limiti
///   - EXIF/GPS verisi silme
///   - Dosya adını sunucu üretir (kullanıcı adı kullanılmaz)
///   - Path traversal engelleme
///   - Yüklenen dosyalar çalıştırılabilir dizinde durmaz
/// </summary>
public interface IImageStorage
{
    /// <summary>
    /// Görsel yükler, EXIF/GPS verisini siler, WebP varyantları üretir.
    /// </summary>
    /// <param name="imageStream">Ham görsel verisi</param>
    /// <param name="originalFileName">Özgün dosya adı (yalnızca uzantı kontrolü için; sunucu kendi adını üretir)</param>
    /// <param name="cancellationToken">İptal belirteci</param>
    Task<ImageUploadResult> UploadAsync(
        Stream imageStream,
        string originalFileName,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Görseli ve tüm WebP varyantlarını siler.
    /// </summary>
    Task DeleteAsync(string storageKey, CancellationToken cancellationToken = default);

    /// <summary>
    /// Görsel için web erişim URL'si döner (ör. /media/products/abc123_800.webp).
    /// </summary>
    string GetUrl(string storageKey, ImageSize size);
}

public sealed record ImageUploadResult(
    string StorageKey,
    IReadOnlyList<ImageVariant> Variants
);

public sealed record ImageVariant(
    ImageSize Size,
    string RelativePath,
    int Width,
    int Height,
    long FileSizeBytes
);

/// <summary>
/// Üretilen WebP varyant boyutları (piksel olarak uzun kenar).
/// </summary>
public enum ImageSize
{
    Small = 400,
    Medium = 800,
    Large = 1600
}
