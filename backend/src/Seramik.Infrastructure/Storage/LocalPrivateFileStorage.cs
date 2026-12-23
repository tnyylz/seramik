using Microsoft.Extensions.Configuration;
using Seramik.Application.Common.Interfaces;
using SkiaSharp;

namespace Seramik.Infrastructure.Storage;

public sealed class LocalPrivateFileStorage : IPrivateFileStorage
{
    private const long MaxFileSizeBytes = 10 * 1024 * 1024; // 10 MB
    private const int MaxPixelDimension = 8000;
    private const long MaxTotalPixels = 40_000_000; // 40 MP
    private const int MaxStoredEdge = 1600;
    private const int WebPQuality = 85;

    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".webp"
    };

    private readonly string _rootPath;
    private readonly string _privateRootPath;

    public LocalPrivateFileStorage(IConfiguration configuration)
    {
        var rootPath = configuration["Storage:RootPath"];
        if (string.IsNullOrWhiteSpace(rootPath))
        {
            throw new InvalidOperationException("'Storage:RootPath' yapılandırması eksik.");
        }

        _rootPath = Path.GetFullPath(rootPath);
        _privateRootPath = Path.GetFullPath(Path.Combine(_rootPath, "private"));
        Directory.CreateDirectory(_privateRootPath);
    }

    public async Task<PrivateFileUploadResult> UploadImageAsync(
        Stream imageStream,
        string originalFileName,
        string subFolder,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(imageStream);

        var ext = Path.GetExtension(originalFileName);
        if (string.IsNullOrWhiteSpace(ext) || !AllowedExtensions.Contains(ext))
        {
            throw new InvalidOperationException("Desteklenmeyen dosya uzantısı. Yalnızca JPEG, PNG ve WebP kabul edilir.");
        }

        using var ms = new MemoryStream();
        await CopyWithLimitAsync(imageStream, ms, MaxFileSizeBytes, cancellationToken);
        var bytes = ms.ToArray();

        if (bytes.Length < 12 || !HasValidMagicBytes(bytes))
        {
            throw new InvalidOperationException("Geçersiz görsel içeriği (magic bytes doğrulaması başarısız).");
        }

        using var data = SKData.CreateCopy(bytes);
        using var codec = SKCodec.Create(data)
            ?? throw new InvalidOperationException("Görsel dosyası okunamadı veya bozuk.");

        var info = codec.Info;
        if (info.Width <= 0 || info.Height <= 0 ||
            info.Width > MaxPixelDimension || info.Height > MaxPixelDimension ||
            (long)info.Width * info.Height > MaxTotalPixels)
        {
            throw new InvalidOperationException(
                $"Görsel boyutları izin verilen sınırı aşıyor (en fazla {MaxPixelDimension}px ve {MaxTotalPixels / 1_000_000}MP).");
        }

        using var rawBitmap = SKBitmap.Decode(codec)
            ?? throw new InvalidOperationException("Görsel bitmap olarak çözümlenemedi.");

        using var orientedBitmap = ApplyExifOrientation(rawBitmap, codec.EncodedOrigin);
        using var resized = ResizeKeepingAspectRatio(orientedBitmap, MaxStoredEdge);
        using var image = SKImage.FromBitmap(resized);
        using var encoded = image.Encode(SKEncodedImageFormat.Webp, WebPQuality)
            ?? throw new InvalidOperationException("WebP kodlaması başarısız oldu.");

        var safeSub = string.Join("/", subFolder.Split(['/', '\\'], StringSplitOptions.RemoveEmptyEntries)
            .Select(s => s.Replace("..", string.Empty, StringComparison.Ordinal)));

        var storageKey = string.IsNullOrWhiteSpace(safeSub)
            ? $"private/{Guid.NewGuid():N}.webp"
            : $"private/{safeSub}/{Guid.NewGuid():N}.webp";

        var fullPath = ResolveSafePrivatePath(storageKey);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);

        var encodedBytes = encoded.ToArray();
        await File.WriteAllBytesAsync(fullPath, encodedBytes, cancellationToken);

        return new PrivateFileUploadResult(storageKey, "image/webp", encodedBytes.Length);
    }

    public async Task<byte[]> ReadBytesAsync(string storageKey, CancellationToken cancellationToken = default)
    {
        var fullPath = ResolveSafePrivatePath(storageKey);
        if (!File.Exists(fullPath))
        {
            throw new KeyNotFoundException("Ek dosya bulunamadı.");
        }

        return await File.ReadAllBytesAsync(fullPath, cancellationToken);
    }

    public Task DeleteAsync(string storageKey, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(storageKey) || storageKey == "[ANONİMLEŞTİRİLDİ]")
        {
            return Task.CompletedTask;
        }

        var fullPath = ResolveSafePrivatePath(storageKey);
        if (File.Exists(fullPath))
        {
            File.Delete(fullPath);
        }

        return Task.CompletedTask;
    }

    private string ResolveSafePrivatePath(string storageKey)
    {
        var normalized = storageKey.Replace('/', Path.DirectorySeparatorChar).TrimStart(Path.DirectorySeparatorChar);
        var fullPath = Path.GetFullPath(Path.Combine(_rootPath, normalized));

        if (!fullPath.StartsWith(_privateRootPath + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Özel depolama dizini dışına erişim engellendi.");
        }

        return fullPath;
    }

    private static async Task CopyWithLimitAsync(
        Stream source,
        Stream destination,
        long maxBytes,
        CancellationToken cancellationToken)
    {
        var buffer = new byte[81920];
        long totalRead = 0;
        int read;
        while ((read = await source.ReadAsync(buffer, cancellationToken)) > 0)
        {
            totalRead += read;
            if (totalRead > maxBytes)
            {
                throw new InvalidOperationException($"Dosya boyutu {maxBytes / (1024 * 1024)} MB sınırını aşıyor.");
            }
            await destination.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
        }
    }

    private static bool HasValidMagicBytes(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length >= 3 && bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF)
            return true;

        if (bytes.Length >= 8 &&
            bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47 &&
            bytes[4] == 0x0D && bytes[5] == 0x0A && bytes[6] == 0x1A && bytes[7] == 0x0A)
            return true;

        if (bytes.Length >= 12 &&
            bytes[0] == 0x52 && bytes[1] == 0x49 && bytes[2] == 0x46 && bytes[3] == 0x46 &&
            bytes[8] == 0x57 && bytes[9] == 0x45 && bytes[10] == 0x42 && bytes[11] == 0x50)
            return true;

        return false;
    }

    private static SKBitmap ResizeKeepingAspectRatio(SKBitmap source, int maxEdge)
    {
        var longest = Math.Max(source.Width, source.Height);
        if (longest <= maxEdge)
        {
            return source.Copy();
        }

        var scale = (double)maxEdge / longest;
        var targetWidth = Math.Max(1, (int)Math.Round(source.Width * scale));
        var targetHeight = Math.Max(1, (int)Math.Round(source.Height * scale));

        var targetInfo = new SKImageInfo(targetWidth, targetHeight, source.ColorType, source.AlphaType);
        return source.Resize(targetInfo, new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear))
            ?? source.Copy();
    }

    private static SKBitmap ApplyExifOrientation(SKBitmap bitmap, SKEncodedOrigin origin)
    {
        if (origin is SKEncodedOrigin.TopLeft or SKEncodedOrigin.Default)
        {
            return bitmap.Copy();
        }

        var rotated = origin switch
        {
            SKEncodedOrigin.RightTop or SKEncodedOrigin.LeftBottom => new SKBitmap(bitmap.Height, bitmap.Width),
            _ => new SKBitmap(bitmap.Width, bitmap.Height)
        };

        using var canvas = new SKCanvas(rotated);
        switch (origin)
        {
            case SKEncodedOrigin.BottomRight:
                canvas.RotateDegrees(180, bitmap.Width / 2f, bitmap.Height / 2f);
                break;
            case SKEncodedOrigin.RightTop:
                canvas.Translate(rotated.Width, 0);
                canvas.RotateDegrees(90);
                break;
            case SKEncodedOrigin.LeftBottom:
                canvas.Translate(0, rotated.Height);
                canvas.RotateDegrees(270);
                break;
        }

        canvas.DrawBitmap(bitmap, 0, 0);
        return rotated;
    }
}
