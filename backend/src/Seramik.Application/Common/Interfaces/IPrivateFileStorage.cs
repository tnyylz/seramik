namespace Seramik.Application.Common.Interfaces;

/// <summary>
/// Kişiye özel sipariş referans görselleri gibi herkese açık /media altında
/// servis edilmemesi gereken özel dosyalar için depolama arayüzü.
/// </summary>
public interface IPrivateFileStorage
{
    Task<PrivateFileUploadResult> UploadImageAsync(
        Stream imageStream,
        string originalFileName,
        string subFolder,
        CancellationToken cancellationToken = default);

    Task<byte[]> ReadBytesAsync(
        string storageKey,
        CancellationToken cancellationToken = default);

    Task DeleteAsync(
        string storageKey,
        CancellationToken cancellationToken = default);
}

public sealed record PrivateFileUploadResult(
    string StorageKey,
    string ContentType,
    long FileSizeBytes
);
