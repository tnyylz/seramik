using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;
using Seramik.Application.Modules.Cart;
using Seramik.Application.Modules.Orders;
using Seramik.Application.Modules.Payments;
using Seramik.Domain.Modules.Catalog;
using Seramik.Domain.Modules.Inventory;
using Seramik.Domain.Modules.Orders;
using Seramik.Domain.Modules.Payments;
using Seramik.Infrastructure.Identity;
using Seramik.Infrastructure.Persistence;
using Shouldly;
using Xunit;

namespace Seramik.IntegrationTests;

public sealed class FakePaymentGateway : IPaymentGateway
{
    public Func<string, string, GatewayRetrieveResult>? OnRetrieve { get; set; }
    public Func<GatewayRefundRequest, GatewayRefundResult>? OnRefund { get; set; }

    public Task<GatewayInitializeResult> InitializeCheckoutFormAsync(
        GatewayInitializeRequest request,
        CancellationToken ct = default)
    {
        var token = "fake-token-" + Guid.NewGuid().ToString("N");
        return Task.FromResult(new GatewayInitializeResult(
            true,
            token,
            $"https://sandbox-merchant.iyzipay.com/checkoutform/{token}",
            "<div/>",
            null,
            "{}"));
    }

    public Task<GatewayRetrieveResult> RetrieveCheckoutFormAsync(
        string token,
        string conversationId,
        CancellationToken ct = default)
    {
        if (OnRetrieve is not null)
        {
            return Task.FromResult(OnRetrieve(token, conversationId));
        }

        return Task.FromResult(new GatewayRetrieveResult(
            true,
            "SUCCESS",
            "iyzi-pay-" + Guid.NewGuid().ToString("N")[..10],
            conversationId,
            0m,
            "TRY",
            null,
            "{}"));
    }

    public Task<GatewayRefundResult> RefundAsync(
        GatewayRefundRequest request,
        CancellationToken ct = default)
    {
        if (OnRefund is not null)
        {
            return Task.FromResult(OnRefund(request));
        }

        return Task.FromResult(new GatewayRefundResult(
            true,
            "iyzi-ref-" + Guid.NewGuid().ToString("N")[..8],
            null,
            "{}"));
    }
}

public sealed class Phase4WebApplicationFactory : WebApplicationFactory<Program>, IDisposable
{
    private readonly string _tempRoot;
    public FakePaymentGateway FakeGateway { get; } = new();

    public Phase4WebApplicationFactory()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), "seramik_p4_test_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempRoot);

        var dbName = new NpgsqlConnectionStringBuilder(TestDatabaseFixture.TestConnectionString).Database ?? string.Empty;
        if (!dbName.EndsWith("_test", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException($"Test factory yalnızca '_test' DB ile çalışabilir. Mevcut: '{dbName}'");
        }
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Default"] = TestDatabaseFixture.TestConnectionString,
                ["Storage:RootPath"] = Path.Combine(_tempRoot, "uploads"),
                ["Email:FileOutputPath"] = Path.Combine(_tempRoot, "mail"),
                ["Auth:RateLimitPermitCount"] = "500",
                ["Iyzico:CallbackUrl"] = "http://localhost:5080/api/v1/payments/iyzico/callback",
                ["Cors:AllowedOrigins:0"] = "http://localhost:3000"
            });
        });

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IPaymentGateway>();
            services.AddSingleton<IPaymentGateway>(FakeGateway);
        });
    }

    public new void Dispose()
    {
        base.Dispose();
        if (Directory.Exists(_tempRoot))
        {
            try { Directory.Delete(_tempRoot, recursive: true); } catch { }
        }
    }
}

public class Phase4CommerceTests
{
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };

    private static async Task<string> FetchCsrfAsync(HttpClient client)
    {
        var res = await client.GetAsync("/api/v1/auth/csrf");
        res.EnsureSuccessStatusCode();
        var doc = await res.Content.ReadFromJsonAsync<JsonElement>();
        return doc.GetProperty("token").GetString()!;
    }

    private static async Task<HttpResponseMessage> PostCsrfAsync<T>(HttpClient client, string url, T body)
    {
        var token = await FetchCsrfAsync(client);
        using var req = new HttpRequestMessage(HttpMethod.Post, url) { Content = JsonContent.Create(body) };
        req.Headers.Add("X-XSRF-TOKEN", token);
        return await client.SendAsync(req);
    }

    private static async Task<(Guid categoryId, Guid productId, Guid stockItemId)> SeedProductAsync(
        IServiceProvider sp,
        ProductType type,
        decimal price,
        int stockOnHand)
    {
        using var scope = sp.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var cat = new Category { IsActive = true, SortOrder = 1 };
        cat.Translations.Add(new CategoryTranslation { Locale = "tr", Name = "Test Kat", Slug = "test-kat-" + Guid.NewGuid().ToString("N")[..6] });
        db.Categories.Add(cat);

        var prod = new Product
        {
            CategoryId = cat.Id,
            ProductType = type,
            BasePrice = price,
            Currency = "TRY",
            IsActive = true
        };
        prod.Translations.Add(new ProductTranslation { Locale = "tr", Name = "Test Vazo", Slug = "test-vazo-" + Guid.NewGuid().ToString("N")[..6] });
        db.Products.Add(prod);

        var stock = new StockItem
        {
            ProductId = prod.Id,
            QuantityOnHand = stockOnHand,
            QuantityReserved = 0
        };
        db.StockItems.Add(stock);
        await db.SaveChangesAsync();

        return (cat.Id, prod.Id, stock.Id);
    }

    [Fact]
    public async Task UniqueProduct_CannotBeReservedByTwoCarts_UntilExpired()
    {
        using var factory = new Phase4WebApplicationFactory();
        var (_, productId, stockItemId) = await SeedProductAsync(factory.Services, ProductType.Unique, 800m, 1);

        using var client1 = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });
        using var client2 = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });

        // 1. İstemci tek seferlik parçayı sepete ekler -> başarılı
        var res1 = await PostCsrfAsync(client1, "/api/v1/cart/items", new AddCartItemRequest(productId, null, 1));
        res1.StatusCode.ShouldBe(HttpStatusCode.OK);

        // 2. İstemci aynı tek seferlik parçayı sepete ekleyemez -> 400
        var res2 = await PostCsrfAsync(client2, "/api/v1/cart/items", new AddCartItemRequest(productId, null, 1));
        res2.StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        // Rezervasyonun süresini geçmişe çek (süresi dolmuş senaryosu)
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.StockReservations
                .Where(r => r.StockItemId == stockItemId)
                .ExecuteUpdateAsync(s => s.SetProperty(r => r.ExpiresAt, DateTimeOffset.UtcNow.AddMinutes(-5)));
        }

        // Artık 2. istemci ekleyebilmeli (aynı transaction'da eski rezervasyon Expired olur)
        var res2Retry = await PostCsrfAsync(client2, "/api/v1/cart/items", new AddCartItemRequest(productId, null, 1));
        res2Retry.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task MultipleProduct_ExceedingStock_Rejected()
    {
        using var factory = new Phase4WebApplicationFactory();
        var (_, productId, _) = await SeedProductAsync(factory.Services, ProductType.Multiple, 200m, 2);

        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });
        var res = await PostCsrfAsync(client, "/api/v1/cart/items", new AddCartItemRequest(productId, null, 3));
        res.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task IyzicoCallback_IsIdempotent_OnlyOnePaymentAndOneStockDeduction()
    {
        using var factory = new Phase4WebApplicationFactory();
        var (_, productId, stockItemId) = await SeedProductAsync(factory.Services, ProductType.Multiple, 2000m, 5);

        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true, AllowAutoRedirect = false });
        (await PostCsrfAsync(client, "/api/v1/cart/items", new AddCartItemRequest(productId, null, 2))).StatusCode.ShouldBe(HttpStatusCode.OK);

        var checkoutRes = await PostCsrfAsync(client, "/api/v1/checkout", new CheckoutRequest(
            "guest@example.com", "05321112233", null,
            new AddressSnapshotInput("Ali", "Kaya", "05321112233", "Moda Cad. 1", null, "İstanbul", "Kadıköy", "34710"),
            true, null, false, null, true, true, "tr"));
        checkoutRes.StatusCode.ShouldBe(HttpStatusCode.OK);
        var order = await checkoutRes.Content.ReadFromJsonAsync<OrderDetailDto>(JsonOpts);
        order!.TotalAmount.ShouldBe(4000m); // >= 1500 ücretsiz kargo

        var initRes = await PostCsrfAsync(client, "/api/v1/payments/iyzico/initialize",
            new InitializeIyzicoRequest(order.OrderNumber, "guest@example.com", "tr"));
        initRes.StatusCode.ShouldBe(HttpStatusCode.OK);
        var initDto = await initRes.Content.ReadFromJsonAsync<InitializeIyzicoResponse>();

        var sharedIyzicoPaymentId = "iyz-idemp-" + Guid.NewGuid().ToString("N")[..8];
        factory.FakeGateway.OnRetrieve = (_, convId) => new GatewayRetrieveResult(
            true, "SUCCESS", sharedIyzicoPaymentId, convId, 4000m, "TRY", null, "{}");

        // Callback 1. çağrı
        var cb1 = await client.PostAsync("/api/v1/payments/iyzico/callback",
            new FormUrlEncodedContent(new Dictionary<string, string> { ["token"] = initDto!.Token }));
        cb1.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        cb1.Headers.Location!.ToString().ShouldContain("payment=success");

        // Callback 2. çağrı (aynı token) -> idempotent
        var cb2 = await client.PostAsync("/api/v1/payments/iyzico/callback",
            new FormUrlEncodedContent(new Dictionary<string, string> { ["token"] = initDto.Token }));
        cb2.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        cb2.Headers.Location!.ToString().ShouldContain("payment=success");

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var stock = await db.StockItems.FirstAsync(s => s.Id == stockItemId);
        stock.QuantityOnHand.ShouldBe(3); // 5 - 2 = 3 (yalnızca 1 kez düştü)
        stock.QuantityReserved.ShouldBe(0);
    }

    [Fact]
    public async Task IyzicoCallback_AmountOrConversationMismatch_Rejected()
    {
        using var factory = new Phase4WebApplicationFactory();
        var (_, productId, _) = await SeedProductAsync(factory.Services, ProductType.Multiple, 1600m, 5);

        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true, AllowAutoRedirect = false });
        await PostCsrfAsync(client, "/api/v1/cart/items", new AddCartItemRequest(productId, null, 1));

        var checkoutRes = await PostCsrfAsync(client, "/api/v1/checkout", new CheckoutRequest(
            "mismatch@example.com", "05321112233", null,
            new AddressSnapshotInput("Ali", "Kaya", "05321112233", "Moda Cad. 1", null, "İstanbul", "Kadıköy", null),
            true, null, false, null, true, true, "tr"));
        var order = await checkoutRes.Content.ReadFromJsonAsync<OrderDetailDto>(JsonOpts);

        var initRes = await PostCsrfAsync(client, "/api/v1/payments/iyzico/initialize",
            new InitializeIyzicoRequest(order!.OrderNumber, "mismatch@example.com", "tr"));
        var initDto = await initRes.Content.ReadFromJsonAsync<InitializeIyzicoResponse>();

        // Sahte gateway yanlış tutar döndürüyor (1600 yerine 100!)
        factory.FakeGateway.OnRetrieve = (_, convId) => new GatewayRetrieveResult(
            true, "SUCCESS", "iyz-mismatch", convId, 100m, "TRY", null, "{}");

        var cb = await client.PostAsync("/api/v1/payments/iyzico/callback",
            new FormUrlEncodedContent(new Dictionary<string, string> { ["token"] = initDto!.Token }));
        cb.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        cb.Headers.Location!.ToString().ShouldContain("payment=failed");

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var dbOrder = await db.Orders.FirstAsync(o => o.Id == order.Id);
        dbOrder.Status.ShouldBe(OrderStatus.PaymentFailed);
    }

    [Fact]
    public async Task Checkout_WithoutLegalConsent_And_ClientPriceTampering_HandledSafely()
    {
        using var factory = new Phase4WebApplicationFactory();
        var (_, productId, _) = await SeedProductAsync(factory.Services, ProductType.Multiple, 500m, 5);

        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });

        // İstemci gövdesinde unitPrice=1 gönderse bile DTO/sunucu bunu yok sayar; sunucu 500m hesaplar
        var token = await FetchCsrfAsync(client);
        using var addReq = new HttpRequestMessage(HttpMethod.Post, "/api/v1/cart/items")
        {
            Content = JsonContent.Create(new { productId, quantity = 1, unitPrice = 1.00m })
        };
        addReq.Headers.Add("X-XSRF-TOKEN", token);
        var addRes = await client.SendAsync(addReq);
        addRes.StatusCode.ShouldBe(HttpStatusCode.OK);
        var cart = await addRes.Content.ReadFromJsonAsync<CartDto>(JsonOpts);
        cart!.Subtotal.ShouldBe(500m);

        // Yasal onay false -> reddedilir (400)
        var badCheckout = await PostCsrfAsync(client, "/api/v1/checkout", new CheckoutRequest(
            "legal@example.com", "05321112233", null,
            new AddressSnapshotInput("Ali", "Kaya", "05321112233", "Moda Cad. 1", null, "İstanbul", "Kadıköy", null),
            true, null, false, null, false, true, "tr"));
        badCheckout.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Order_Idor_GuestCannotReadAnotherOrder()
    {
        using var factory = new Phase4WebApplicationFactory();
        var (_, productId, _) = await SeedProductAsync(factory.Services, ProductType.Multiple, 500m, 5);

        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });
        await PostCsrfAsync(client, "/api/v1/cart/items", new AddCartItemRequest(productId, null, 1));

        var checkoutRes = await PostCsrfAsync(client, "/api/v1/checkout", new CheckoutRequest(
            "owner@example.com", "05321112233", null,
            new AddressSnapshotInput("Ali", "Kaya", "05321112233", "Moda Cad. 1", null, "İstanbul", "Kadıköy", null),
            true, null, false, null, true, true, "tr"));
        var order = await checkoutRes.Content.ReadFromJsonAsync<OrderDetailDto>(JsonOpts);

        // Yanlış e-posta ile sorgu -> 404
        var wrongEmailRes = await client.GetAsync($"/api/v1/orders/{order!.OrderNumber}?email=hacker@example.com");
        wrongEmailRes.StatusCode.ShouldBe(HttpStatusCode.NotFound);

        // Doğru e-posta ile sorgu -> 200
        var okRes = await client.GetAsync($"/api/v1/orders/{order.OrderNumber}?email=owner@example.com");
        okRes.StatusCode.ShouldBe(HttpStatusCode.OK);
    }
}
