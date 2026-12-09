using Microsoft.Extensions.Configuration;
using Seramik.Application.Common.Interfaces;
using SkiaSharp;

namespace Seramik.Infrastructure.Storage;

public sealed class LocalImageStorage : IImageStorage
{
    private const long MaxFileSizeBytes = 10 * 1024 * 1024; // 10 MB
    private const int MaxPixelDimension = 8000;
    private const long MaxTotalPixels = 40_000_000; // 40 MP
    private const int WebPQuality = 85;

    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".webp"
    };

    private readonly string _mediaRootPath;

    public LocalImageStorage(IConfiguration configuration)
    {
        var rootPath = configuration["Storage:RootPath"];
        if (string.IsNullOrWhiteSpace(rootPath))
        {
            throw new InvalidOperationException("'Storage:RootPath' yapılandırması eksik.");
        }

        _mediaRootPath = Path.GetFullPath(Path.Combine(rootPath, "media"));
        Directory.CreateDirectory(_mediaRootPath);
        Directory.CreateDirectory(Path.Combine(_mediaRootPath, "products"));
    }

    public async Task<ImageUploadResult> UploadAsync(
        Stream imageStream,
        string originalFileName,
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

        // SkiaSharp ile decode (hem içerik bütünlüğü doğrulaması hem piksel limiti)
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

        // Sunucu tarafından üretilen benzersiz anahtar (EXIF/GPS verisi WebP encode sırasında tamamen atılır)
        var storageKey = $"products/{Guid.NewGuid():N}";
        var variants = new List<ImageVariant>();

        foreach (ImageSize size in Enum.GetValues<ImageSize>())
        {
            var targetMax = (int)size;
            using var resized = ResizeKeepingAspectRatio(orientedBitmap, targetMax);
            using var image = SKImage.FromBitmap(resized);
            using var encoded = image.Encode(SKEncodedImageFormat.Webp, WebPQuality)
                ?? throw new InvalidOperationException("WebP kodlaması başarısız oldu.");

            var relativePath = $"{storageKey}_{targetMax}.webp";
            var fullPath = ResolveSafeMediaPath(relativePath);
            Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);

            var encodedBytes = encoded.ToArray();
            await File.WriteAllBytesAsync(fullPath, encodedBytes, cancellationToken);

            variants.Add(new ImageVariant(
                size,
                $"/media/{relativePath}",
                resized.Width,
                resized.Height,
                encodedBytes.Length));
        }

        return new ImageUploadResult(storageKey, variants);
    }

    public Task DeleteAsync(string storageKey, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(storageKey))
        {
            return Task.CompletedTask;
        }

        foreach (ImageSize size in Enum.GetValues<ImageSize>())
        {
            var relativePath = $"{storageKey}_{(int)size}.webp";
            var fullPath = ResolveSafeMediaPath(relativePath);
            if (File.Exists(fullPath))
            {
                File.Delete(fullPath);
            }
        }

        return Task.CompletedTask;
    }

    public string GetUrl(string storageKey, ImageSize size)
    {
        if (string.IsNullOrWhiteSpace(storageKey))
        {
            return string.Empty;
        }

        var normalized = storageKey.Replace('\\', '/').TrimStart('/');
        if (normalized.Contains("..", StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Geçersiz storageKey.");
        }

        return $"/media/{normalized}_{(int)size}.webp";
    }

    private string ResolveSafeMediaPath(string relativePath)
    {
        var sanitized = relativePath.Replace('/', Path.DirectorySeparatorChar).TrimStart(Path.DirectorySeparatorChar);
        var fullPath = Path.GetFullPath(Path.Combine(_mediaRootPath, sanitized));

        if (!fullPath.StartsWith(_mediaRootPath + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Path traversal girişimi engellendi.");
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
        // JPEG: FF D8 FF
        if (bytes.Length >= 3 && bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF)
            return true;

        // PNG: 89 50 4E 47 0D 0A 1A 0A
        if (bytes.Length >= 8 &&
            bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47 &&
            bytes[4] == 0x0D && bytes[5] == 0x0A && bytes[6] == 0x1A && bytes[7] == 0x0A)
            return true;

        // WebP: "RIFF" .... "WEBP"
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
