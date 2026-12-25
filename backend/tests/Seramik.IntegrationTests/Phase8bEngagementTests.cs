using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Seramik.Application.Modules.Catalog;
using Seramik.Domain.Modules.Catalog;
using Seramik.Domain.Modules.Inventory;
using Seramik.Domain.Modules.Notifications;
using Seramik.Infrastructure.Identity;
using Seramik.Infrastructure.Persistence;
using Shouldly;
using Xunit;

namespace Seramik.IntegrationTests;

public sealed class Phase8bEngagementTests : IAsyncLifetime
{
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly Phase5And6WebApplicationFactory _factory;
    private readonly HttpClient _client;

    public Phase8bEngagementTests()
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

    private async Task<HttpResponseMessage> PutWithCsrfAsync<T>(HttpClient client, string url, T body)
    {
        var csrfRes = await client.GetAsync("/api/v1/auth/csrf");
        csrfRes.EnsureSuccessStatusCode();
        var doc = await csrfRes.Content.ReadFromJsonAsync<JsonElement>();
        var csrf = doc.GetProperty("token").GetString()!;

        using var req = new HttpRequestMessage(HttpMethod.Put, url) { Content = JsonContent.Create(body) };
        req.Headers.Add("X-XSRF-TOKEN", csrf);
        return await client.SendAsync(req);
    }

    private async Task CreateAndLoginUserAsync(HttpClient client, string email, string role)
    {
        using var scope = _factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<ApplicationRole>>();

        if (!await roleManager.RoleExistsAsync(role))
            await roleManager.CreateAsync(new ApplicationRole { Name = role });

        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            FirstName = "Test",
            LastName = role,
            EmailConfirmed = true
        };
        (await userManager.CreateAsync(user, "Seramik123!")).Succeeded.ShouldBeTrue();
        await userManager.AddToRoleAsync(user, role);

        var loginResp = await PostWithCsrfAsync(client, "/api/v1/auth/login", new { email, password = "Seramik123!" });
        loginResp.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    private async Task<Guid> SeedZeroStockProductAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var cat = new Category
        {
            IsActive = true,
            Translations = [new CategoryTranslation { Locale = "tr", Name = "Tabak", Slug = $"tabak-{Guid.NewGuid():N}"[..16] }]
        };
        db.Categories.Add(cat);
        var prod = new Product
        {
            CategoryId = cat.Id,
            ProductType = ProductType.Multiple,
            BasePrice = 200m,
            IsActive = true,
            Translations = [new ProductTranslation { Locale = "tr", Name = "Seramik Tabak", Slug = $"tabak-p-{Guid.NewGuid():N}"[..16] }]
        };
        db.Products.Add(prod);
        db.StockItems.Add(new StockItem { ProductId = prod.Id, QuantityOnHand = 0, QuantityReserved = 0 });
        await db.SaveChangesAsync();
        return prod.Id;
    }

    [Fact]
    public async Task BackInStock_Subscription_Sends_Single_Email_When_Stock_Replenished()
    {
        var productId = await SeedZeroStockProductAsync();
        var email = $"stok_{Guid.NewGuid():N}@seramik.test";

        var subResp = await PostWithCsrfAsync(_client, $"/api/v1/products/{productId}/back-in-stock", new
        {
            productVariantId = (Guid?)null,
            email
        });
        subResp.StatusCode.ShouldBe(HttpStatusCode.OK);

        using var adminClient = _factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions { HandleCookies = true });
        await CreateAndLoginUserAsync(adminClient, $"admin8b_{Guid.NewGuid():N}@seramik.test", "Admin");

        // İlk stok girişi -> bildirim gider
        var adj1 = await PutWithCsrfAsync(adminClient, "/api/v1/admin/stock", new AdjustStockRequest(productId, null, 5, "Yeni parti"));
        adj1.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        // İkinci stok girişi -> tekrar bildirim gitmez
        var adj2 = await PutWithCsrfAsync(adminClient, "/api/v1/admin/stock", new AdjustStockRequest(productId, null, 2, "Ek parti"));
        adj2.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var emails = await db.EmailOutboxes.AsNoTracking()
            .Where(e => e.ToAddress == email && e.Subject.Contains("Tekrar Stokta"))
            .ToListAsync();
        emails.Count.ShouldBe(1);

        var sub = await db.BackInStockSubscriptions.AsNoTracking().FirstAsync(s => s.ProductId == productId && s.GuestEmail == email);
        sub.IsNotified.ShouldBeTrue();
        sub.NotifiedAt.ShouldNotBeNull();
    }

    [Fact]
    public async Task Favorites_Requires_Auth_And_Is_Scoped_To_User()
    {
        var productId = await SeedZeroStockProductAsync();

        // Anonim istek 401 döner
        var anonResp = await PostWithCsrfAsync(_client, $"/api/v1/favorites/{productId}", new { });
        anonResp.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        // Kullanıcı 1 ekler, Kullanıcı 2 listesinde göremez
        using var c1 = _factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions { HandleCookies = true });
        using var c2 = _factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions { HandleCookies = true });

        await CreateAndLoginUserAsync(c1, $"u1_{Guid.NewGuid():N}@seramik.test", "Customer");
        await CreateAndLoginUserAsync(c2, $"u2_{Guid.NewGuid():N}@seramik.test", "Customer");

        (await PostWithCsrfAsync(c1, $"/api/v1/favorites/{productId}", new { })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var u1List = await c1.GetFromJsonAsync<List<ProductListItemDto>>("/api/v1/favorites?locale=tr", JsonOpts);
        u1List.ShouldNotBeNull();
        u1List.Count.ShouldBe(1);
        u1List[0].Id.ShouldBe(productId);

        var u2List = await c2.GetFromJsonAsync<List<ProductListItemDto>>("/api/v1/favorites?locale=tr", JsonOpts);
        u2List.ShouldNotBeNull();
        u2List.ShouldBeEmpty();
    }

    [Fact]
    public void SanitizePlainText_Preserves_Turkish_Characters_And_Escapes_Script()
    {
        var sanitized = Seramik.Application.Common.Security.MarkdownSanitizer
            .SanitizePlainText("Çok güzel şık çömlek ğüöçşıİĞÜÖÇŞ <script>alert(1)</script>");

        sanitized.ShouldContain("Çok güzel şık çömlek ğüöçşıİĞÜÖÇŞ");
        sanitized.ShouldContain("&lt;script&gt;");
        sanitized.ShouldNotContain("<script>");
    }

    [Fact]
    public async Task Product_Recommendations_Returns_Similar_And_AlsoBought()
    {
        Guid mainId;
        Guid similarId;
        Guid alsoBoughtId;

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var cat1 = new Category
            {
                IsActive = true,
                Translations = [new CategoryTranslation { Locale = "tr", Name = "Vazo", Slug = $"vazo-{Guid.NewGuid():N}"[..16] }]
            };
            var cat2 = new Category
            {
                IsActive = true,
                Translations = [new CategoryTranslation { Locale = "tr", Name = "Mumluk", Slug = $"mum-{Guid.NewGuid():N}"[..16] }]
            };
            db.Categories.AddRange(cat1, cat2);

            var mainProd = new Product
            {
                CategoryId = cat1.Id,
                ProductType = ProductType.Multiple,
                BasePrice = 300m,
                IsActive = true,
                Translations = [new ProductTranslation { Locale = "tr", Name = "Ana Vazo", Slug = $"ana-vazo-{Guid.NewGuid():N}"[..18] }]
            };
            var simProd = new Product
            {
                CategoryId = cat1.Id,
                ProductType = ProductType.Multiple,
                BasePrice = 320m,
                IsActive = true,
                Translations = [new ProductTranslation { Locale = "tr", Name = "Benzer Vazo", Slug = $"ben-vazo-{Guid.NewGuid():N}"[..18] }]
            };
            var boughtProd = new Product
            {
                CategoryId = cat2.Id,
                ProductType = ProductType.Multiple,
                BasePrice = 150m,
                IsActive = true,
                Translations = [new ProductTranslation { Locale = "tr", Name = "Birlikte Alınan Mumluk", Slug = $"mumluk-{Guid.NewGuid():N}"[..18] }]
            };
            db.Products.AddRange(mainProd, simProd, boughtProd);

            var order = new Seramik.Domain.Modules.Orders.Order
            {
                OrderNumber = $"SRM-REC-{Guid.NewGuid():N}"[..18],
                Status = Seramik.Domain.Modules.Orders.OrderStatus.Processing,
                ContactEmail = "rec@seramik.test",
                ContactPhone = "05551112233",
                Subtotal = 450m,
                TotalAmount = 450m,
                Currency = "TRY",
                ShippingFirstName = "Test",
                ShippingLastName = "Alıcı",
                ShippingPhone = "05551112233",
                ShippingAddressLine1 = "Adres",
                ShippingCity = "İstanbul",
                ShippingDistrict = "Kadıköy",
                BillingFirstName = "Test",
                BillingLastName = "Alıcı",
                BillingPhone = "05551112233",
                BillingAddressLine1 = "Adres",
                BillingCity = "İstanbul",
                BillingDistrict = "Kadıköy"
            };
            order.Items.Add(new Seramik.Domain.Modules.Orders.OrderItem
            {
                ProductId = mainProd.Id,
                ProductNameSnapshot = "Ana Vazo",
                UnitPriceSnapshot = 300m,
                Quantity = 1,
                TotalPrice = 300m
            });
            order.Items.Add(new Seramik.Domain.Modules.Orders.OrderItem
            {
                ProductId = boughtProd.Id,
                ProductNameSnapshot = "Birlikte Alınan Mumluk",
                UnitPriceSnapshot = 150m,
                Quantity = 1,
                TotalPrice = 150m
            });
            db.Orders.Add(order);
            await db.SaveChangesAsync();

            mainId = mainProd.Id;
            similarId = simProd.Id;
            alsoBoughtId = boughtProd.Id;
        }

        var rec = await _client.GetFromJsonAsync<ProductRecommendationsDto>($"/api/v1/products/{mainId}/recommendations?locale=tr", JsonOpts);
        rec.ShouldNotBeNull();
        rec.SimilarProducts.Any(p => p.Id == similarId).ShouldBeTrue();
        rec.AlsoBoughtProducts.Any(p => p.Id == alsoBoughtId).ShouldBeTrue();
    }

    [Fact]
    public async Task Duplicate_Review_By_Same_User_Returns_Conflict()
    {
        var productId = await SeedZeroStockProductAsync();
        using var c = _factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions { HandleCookies = true });
        await CreateAndLoginUserAsync(c, $"revdup_{Guid.NewGuid():N}@seramik.test", "Customer");

        var r1 = await PostWithCsrfAsync(c, $"/api/v1/products/{productId}/reviews", new { rating = 5, title = "Harika", body = "Çok beğendim" });
        r1.StatusCode.ShouldBe(HttpStatusCode.Created);

        var r2 = await PostWithCsrfAsync(c, $"/api/v1/products/{productId}/reviews", new { rating = 4, title = "Tekrar", body = "İkinci yorum" });
        r2.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task HealthCheck_Includes_Postgresql()
    {
        var resp = await _client.GetAsync("/health");
        resp.StatusCode.ShouldBe(HttpStatusCode.OK);
        var body = await resp.Content.ReadAsStringAsync();
        body.ShouldContain("postgresql");
        body.ShouldContain("Healthy");
    }

    [Fact]
    public async Task Products_Filter_Supports_Search_Price_And_InStockOnly()
    {
        var uniqueTerm = $"eski_{Guid.NewGuid():N}"[..12];
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var cat = new Category
            {
                IsActive = true,
                Translations = [new CategoryTranslation { Locale = "tr", Name = "Kase", Slug = $"kase-{Guid.NewGuid():N}"[..16] }]
            };
            db.Categories.Add(cat);

            var inStockProd = new Product
            {
                CategoryId = cat.Id,
                ProductType = ProductType.Multiple,
                BasePrice = 450m,
                IsActive = true,
                Translations = [new ProductTranslation { Locale = "tr", Name = $"El Yapımı {uniqueTerm} Kase", Slug = $"kase-in-{Guid.NewGuid():N}"[..18] }]
            };
            var outStockProd = new Product
            {
                CategoryId = cat.Id,
                ProductType = ProductType.Multiple,
                BasePrice = 450m,
                IsActive = true,
                Translations = [new ProductTranslation { Locale = "tr", Name = $"Stoksuz {uniqueTerm} Kase", Slug = $"kase-out-{Guid.NewGuid():N}"[..18] }]
            };
            db.Products.AddRange(inStockProd, outStockProd);
            db.StockItems.AddRange(
                new StockItem { ProductId = inStockProd.Id, QuantityOnHand = 4, QuantityReserved = 0 },
                new StockItem { ProductId = outStockProd.Id, QuantityOnHand = 0, QuantityReserved = 0 });
            await db.SaveChangesAsync();
        }

        var result = await _client.GetFromJsonAsync<PagedResult<ProductListItemDto>>(
            $"/api/v1/products?locale=tr&search={uniqueTerm}&minPrice=400&maxPrice=500&inStockOnly=true",
            JsonOpts);
        result.ShouldNotBeNull();
        result.Items.Count.ShouldBe(1);
        result.Items[0].Name.ShouldContain(uniqueTerm);
        result.Items[0].AvailableStock.ShouldBe(4);
    }

    [Fact]
    public async Task Customer_Can_Request_Order_Refund_Once()
    {
        var email = $"refcust_{Guid.NewGuid():N}@seramik.test";
        using var c = _factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions { HandleCookies = true });
        await CreateAndLoginUserAsync(c, email, "Customer");

        string orderNo;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var user = await db.Users.FirstAsync(u => u.Email == email);
            var order = new Seramik.Domain.Modules.Orders.Order
            {
                UserId = user.Id,
                OrderNumber = $"SRM-RF-{Guid.NewGuid():N}"[..16],
                Status = Seramik.Domain.Modules.Orders.OrderStatus.Delivered,
                ContactEmail = email,
                ContactPhone = "05551112233",
                Subtotal = 500m,
                TotalAmount = 500m,
                Currency = "TRY",
                ShippingFirstName = "Test",
                ShippingLastName = "Müşteri",
                ShippingPhone = "05551112233",
                ShippingAddressLine1 = "Adres",
                ShippingCity = "İstanbul",
                ShippingDistrict = "Kadıköy",
                BillingFirstName = "Test",
                BillingLastName = "Müşteri",
                BillingPhone = "05551112233",
                BillingAddressLine1 = "Adres",
                BillingCity = "İstanbul",
                BillingDistrict = "Kadıköy"
            };
            db.Orders.Add(order);
            db.Payments.Add(new Seramik.Domain.Modules.Payments.Payment
            {
                OrderId = order.Id,
                Amount = 500m,
                Currency = "TRY",
                Status = Seramik.Domain.Modules.Payments.PaymentStatus.Paid,
                Provider = "iyzico",
                ConversationId = Guid.NewGuid().ToString("N")
            });
            await db.SaveChangesAsync();
            orderNo = order.OrderNumber;
        }

        var r1 = await PostWithCsrfAsync(c, $"/api/v1/orders/{orderNo}/refund-request", new { reason = "Ürün kırık geldi" });
        r1.StatusCode.ShouldBe(HttpStatusCode.OK);

        var r2 = await PostWithCsrfAsync(c, $"/api/v1/orders/{orderNo}/refund-request", new { reason = "Tekrar talep" });
        r2.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }
}
