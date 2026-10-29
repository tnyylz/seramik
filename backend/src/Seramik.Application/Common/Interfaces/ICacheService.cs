namespace Seramik.Application.Common.Interfaces;

/// <summary>
/// Önbellek soyutlaması.
/// Uygulama: MemoryCacheService (IMemoryCache tabanlı, tek sunucu)
/// İleride: RedisCacheService — yalnızca bu arayüzü uygulayan yeni bir sınıf yeterli.
///
/// Anahtar sözleşmesi (öneri):
///   "catalog:product:{id}"       — ürün detay
///   "catalog:categories"         — kategori listesi
///   "catalog:products:{filter}"  — filtrelenmiş ürün listesi
/// </summary>
public interface ICacheService
{
    /// <summary>Önbellekten değer okur. Yoksa null döner.</summary>
    Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default)
        where T : class;

    /// <summary>Önbelleğe değer yazar. expiry null ise varsayılan TTL uygulanır.</summary>
    Task SetAsync<T>(
        string key,
        T value,
        TimeSpan? expiry = null,
        CancellationToken cancellationToken = default)
        where T : class;

    /// <summary>Önbellekten girdi siler.</summary>
    Task RemoveAsync(string key, CancellationToken cancellationToken = default);

    /// <summary>
    /// Önbellekte varsa getirir; yoksa factory ile üretip önbelleğe yazar.
    /// Thread-safe olmalı (uygulayan sınıfın sorumluluğu).
    /// </summary>
    Task<T> GetOrSetAsync<T>(
        string key,
        Func<CancellationToken, Task<T>> factory,
        TimeSpan? expiry = null,
        CancellationToken cancellationToken = default)
        where T : class;
}
