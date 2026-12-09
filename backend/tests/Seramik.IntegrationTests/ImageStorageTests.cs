using Microsoft.Extensions.Configuration;
using Seramik.Infrastructure.Storage;
using Shouldly;
using SkiaSharp;
using Xunit;

namespace Seramik.IntegrationTests;

public class ImageStorageTests : IDisposable
{
    private readonly string _tempRoot;
    private readonly LocalImageStorage _storage;

    public ImageStorageTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), "seramik_img_test_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempRoot);

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Storage:RootPath"] = _tempRoot
            })
            .Build();

        _storage = new LocalImageStorage(config);
    }

    [Fact]
    public async Task UploadAsync_FakeExtensionWithExeContent_ThrowsInvalidOperationException()
    {
        // "MZ" PE/EXE başlığına sahip sahte .jpg dosyası
        var fakeExeBytes = new byte[] { 0x4D, 0x5A, 0x90, 0x00, 0x03, 0x00, 0x00, 0x00, 0x04, 0x00, 0x00, 0x00, 0xFF, 0xFF };
        using var stream = new MemoryStream(fakeExeBytes);

        var ex = await Should.ThrowAsync<InvalidOperationException>(async () =>
            await _storage.UploadAsync(stream, "malicious_payload.jpg"));

        ex.Message.ShouldContain("magic bytes");
    }

    [Fact]
    public async Task UploadAsync_ValidPng_Generates400_800_1600WebPVariants()
    {
        // 1200x900 geçerli PNG oluştur
        using var bitmap = new SKBitmap(1200, 900);
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(SKColors.Teal);
        }
        using var img = SKImage.FromBitmap(bitmap);
        using var encoded = img.Encode(SKEncodedImageFormat.Png, 100);
        using var stream = new MemoryStream(encoded.ToArray());

        var result = await _storage.UploadAsync(stream, "vazo.png");

        result.StorageKey.ShouldStartWith("products/");
        result.Variants.Count.ShouldBe(3);
        result.Variants.Select(v => (int)v.Size).ShouldBe([400, 800, 1600]);

        foreach (var variant in result.Variants)
        {
            variant.RelativePath.ShouldEndWith(".webp");
            variant.FileSizeBytes.ShouldBeGreaterThan(0);
            var filePath = Path.Combine(_tempRoot, variant.RelativePath.TrimStart('/').Replace('/', Path.DirectorySeparatorChar));
            File.Exists(filePath).ShouldBeTrue();
        }
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot))
        {
            Directory.Delete(_tempRoot, recursive: true);
        }
    }
}
