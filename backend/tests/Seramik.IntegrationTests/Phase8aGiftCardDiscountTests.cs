using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Seramik.Application.Modules.GiftCards;
using Seramik.Application.Modules.Orders;
using Seramik.Domain.Modules.Catalog;
using Seramik.Domain.Modules.GiftCards;
using Seramik.Domain.Modules.Inventory;
using Seramik.Domain.Modules.Notifications;
using Seramik.Domain.Modules.Orders;
using Seramik.Infrastructure.Persistence;
using Shouldly;
using Xunit;

namespace Seramik.IntegrationTests;

public sealed class Phase8aGiftCardDiscountTests : IAsyncLifetime
{
    private readonly Phase5And6WebApplicationFactory _factory;
    private readonly HttpClient _client;

    public Phase8aGiftCardDiscountTests()
    {
        _factory = new Phase5And6WebApplicationFactory();
        _client = _factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
        {
            HandleCookies = true
        });
    }

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
    }

    private async Task<string> GetCsrfTokenAsync()
    {
        var resp = await _client.GetAsync("/api/v1/auth/csrf");
        resp.EnsureSuccessStatusCode();
        var doc = await resp.Content.ReadFromJsonAsync<JsonElement>();
        return doc.GetProperty("token").GetString()!;
    }

    private async Task<HttpResponseMessage> PostWithCsrfAsync<T>(HttpClient client, string url, T body)
    {
        var csrfRes = await client.GetAsync("/api/v1/auth/csrf");
        csrfRes.EnsureSuccessStatusCode();
        var doc = await csrfRes.Content.ReadFromJsonAsync<JsonElement>();
        var csrf = doc.GetProperty("token").GetString()!;

        using var req = new HttpRequestMessage(HttpMethod.Post, url) { Content = JsonContent.Create(body) };
        req.Headers.Add("X-XSRF-TOKEN", csrf);
        return await client.SendAsync(req);
    }

    private async Task<Guid> SeedSimpleProductAsync(decimal price, int stock)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var cat = new Category
        {
            IsActive = true,
            Translations = [new CategoryTranslation { Locale = "tr", Name = "Kupa", Slug = $"kupa-{Guid.NewGuid():N}"[..16] }]
        };
        db.Categories.Add(cat);

        var prod = new Product
        {
            CategoryId = cat.Id,
            ProductType = ProductType.Multiple,
            BasePrice = price,
            IsActive = true,
            Translations = [new ProductTranslation { Locale = "tr", Name = "Seramik Kupa", Slug = $"kupa-p-{Guid.NewGuid():N}"[..16] }]
        };
        db.Products.Add(prod);
        db.StockItems.Add(new StockItem { ProductId = prod.Id, QuantityOnHand = stock, QuantityReserved = 0 });
        await db.SaveChangesAsync();
        return prod.Id;
    }

    [Fact]
    public async Task GiftCard_Cannot_Be_Overdrawn_Across_Concurrent_Checkouts()
    {
        var productId = await SeedSimpleProductAsync(300m, 10);
        var plainCode = $"SRM-RACE-{Guid.NewGuid():N}"[..18];

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var gcSvc = scope.ServiceProvider.GetRequiredService<IGiftCardService>();
            db.GiftCards.Add(new GiftCard
            {
                CodeHash = gcSvc.ComputeCodeHash(plainCode),
                LastFourChars = "9999",
                InitialBalance = 300m,
                CurrentBalance = 300m,
                Status = GiftCardStatus.Active,
                IsActive = true,
                ExpiresAt = DateTimeOffset.UtcNow.AddDays(30)
            });
            await db.SaveChangesAsync();
        }

        // İki ayrı istemci sepete ürün ekler ve aynı hediye çekiyle ödeme dener
        using var c1 = _factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions { HandleCookies = true });
        using var c2 = _factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions { HandleCookies = true });

        (await PostWithCsrfAsync(c1, "/api/v1/cart/items", new { productId, quantity = 1 })).EnsureSuccessStatusCode();
        (await PostWithCsrfAsync(c2, "/api/v1/cart/items", new { productId, quantity = 1 })).EnsureSuccessStatusCode();

        var checkoutBody = new CheckoutRequest(
            "alici@seramik.test",
            "+905551112233",
            null,
            new AddressSnapshotInput("Ali", "Veli", "+905551112233", "Moda Cad. 1", null, "İstanbul", "Kadıköy", null),
            true,
            null,
            false,
            null,
            true,
            true,
            "tr",
            null,
            plainCode);

        var t1 = PostWithCsrfAsync(c1, "/api/v1/checkout", checkoutBody);
        var t2 = PostWithCsrfAsync(c2, "/api/v1/checkout", checkoutBody);
        var results = await Task.WhenAll(t1, t2);

        results.Count(r => r.StatusCode == HttpStatusCode.OK || r.StatusCode == HttpStatusCode.Created).ShouldBe(1);
        results.Count(r => r.StatusCode == HttpStatusCode.BadRequest).ShouldBe(1);

        using var verifyScope = _factory.Services.CreateScope();
        var verifyDb = verifyScope.ServiceProvider.GetRequiredService<AppDbContext>();
        var gcSvcVerify = verifyScope.ServiceProvider.GetRequiredService<IGiftCardService>();
        var card = await verifyDb.GiftCards.AsNoTracking().FirstAsync(g => g.CodeHash == gcSvcVerify.ComputeCodeHash(plainCode));
        card.CurrentBalance.ShouldBe(0m);
        card.Status.ShouldBe(GiftCardStatus.Redeemed);
    }

    [Fact]
    public async Task Expired_Or_Exhausted_DiscountCode_Is_Rejected()
    {
        var productId = await SeedSimpleProductAsync(500m, 5);
        var expiredCode = $"EXP{Guid.NewGuid():N}"[..10].ToUpperInvariant();
        var limitCode = $"LIM{Guid.NewGuid():N}"[..10].ToUpperInvariant();

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.DiscountCodes.AddRange(
                new DiscountCode
                {
                    Code = expiredCode,
                    DiscountType = DiscountType.Percentage,
                    Value = 10m,
                    ValidUntil = DateTimeOffset.UtcNow.AddDays(-1),
                    IsActive = true
                },
                new DiscountCode
                {
                    Code = limitCode,
                    DiscountType = DiscountType.FixedAmount,
                    Value = 50m,
                    MaxUsageCount = 1,
                    UsageCount = 1,
                    IsActive = true
                });
            await db.SaveChangesAsync();
        }

        (await PostWithCsrfAsync(_client, "/api/v1/cart/items", new { productId, quantity = 1 })).EnsureSuccessStatusCode();

        var expResp = await PostWithCsrfAsync(_client, "/api/v1/checkout", new CheckoutRequest(
            "a@seramik.test", "+905551112233", null,
            new AddressSnapshotInput("Ali", "Veli", "+905551112233", "Adres", null, "İstanbul", "Kadıköy", null),
            true, null, false, null, true, true, "tr", expiredCode, null));
        expResp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        var limResp = await PostWithCsrfAsync(_client, "/api/v1/checkout", new CheckoutRequest(
            "a@seramik.test", "+905551112233", null,
            new AddressSnapshotInput("Ali", "Veli", "+905551112233", "Adres", null, "İstanbul", "Kadıköy", null),
            true, null, false, null, true, true, "tr", limitCode, null));
        limResp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task GiftCard_Purchase_And_Activation_Queues_Email_With_Code()
    {
        var recipientEmail = $"hediye_{Guid.NewGuid():N}@seramik.test";
        var resp = await PostWithCsrfAsync(_client, "/api/v1/gift-cards/purchase", new PurchaseGiftCardRequest(
            750m,
            "gonderen@seramik.test",
            "+905551112233",
            recipientEmail,
            "Ece Demir",
            "Mutlu yıllar!",
            true,
            true,
            "tr"));
        resp.StatusCode.ShouldBe(HttpStatusCode.OK);
        var created = await resp.Content.ReadFromJsonAsync<PurchaseGiftCardResponse>();
        created.ShouldNotBeNull();

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var gcSvc = scope.ServiceProvider.GetRequiredService<IGiftCardService>();

        await gcSvc.ActivateOrderGiftCardsAsync(created.OrderId);
        await db.SaveChangesAsync();

        var card = await db.GiftCards.AsNoTracking().FirstAsync(g => g.Id == created.GiftCardId);
        card.Status.ShouldBe(GiftCardStatus.Active);

        var mail = await db.EmailOutboxes.AsNoTracking()
            .FirstOrDefaultAsync(e => e.ToAddress == recipientEmail && e.Status == OutboxStatus.Pending);
        mail.ShouldNotBeNull();
        mail.HtmlBody.ShouldContain("SRM-");
    }
}
