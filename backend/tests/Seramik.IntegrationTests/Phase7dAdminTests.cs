using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Seramik.Api.Controllers.V1;
using Seramik.Application.Common.Security;
using Seramik.Application.Modules.Admin;
using Seramik.Domain.Modules.Catalog;
using Seramik.Domain.Modules.Orders;
using Seramik.Infrastructure.Identity;
using Seramik.Infrastructure.Persistence;
using Shouldly;
using Xunit;

namespace Seramik.IntegrationTests;

public sealed class Phase7dAdminTests : IAsyncLifetime
{
    private readonly Phase5And6WebApplicationFactory _factory;
    private readonly HttpClient _client;

    public Phase7dAdminTests()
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

    private async Task<HttpResponseMessage> PostWithCsrfAsync<T>(string url, T body)
    {
        var csrf = await GetCsrfTokenAsync();
        using var req = new HttpRequestMessage(HttpMethod.Post, url) { Content = JsonContent.Create(body) };
        req.Headers.Add("X-XSRF-TOKEN", csrf);
        return await _client.SendAsync(req);
    }

    private async Task<HttpResponseMessage> PutWithCsrfAsync<T>(string url, T body)
    {
        var csrf = await GetCsrfTokenAsync();
        using var req = new HttpRequestMessage(HttpMethod.Put, url) { Content = JsonContent.Create(body) };
        req.Headers.Add("X-XSRF-TOKEN", csrf);
        return await _client.SendAsync(req);
    }

    private async Task<Guid> CreateAndLoginUserAsync(string email, string role)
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
        var res = await userManager.CreateAsync(user, "Seramik123!");
        res.Succeeded.ShouldBeTrue();
        await userManager.AddToRoleAsync(user, role);

        var loginResp = await PostWithCsrfAsync("/api/v1/auth/login", new { email, password = "Seramik123!" });
        loginResp.StatusCode.ShouldBe(HttpStatusCode.OK);
        return user.Id;
    }

    [Fact]
    public async Task Review_Is_Only_Visible_Publicly_After_Approval_And_Sanitized()
    {
        Guid productId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var cat = new Category
            {
                IsActive = true,
                Translations = [new CategoryTranslation { Locale = "tr", Name = "Kat", Slug = $"kat-{Guid.NewGuid():N}"[..16] }]
            };
            db.Categories.Add(cat);
            var prod = new Product
            {
                CategoryId = cat.Id,
                BasePrice = 100m,
                IsActive = true,
                Translations = [new ProductTranslation { Locale = "tr", Name = "Vazo", Slug = $"vazo-{Guid.NewGuid():N}"[..16] }]
            };
            db.Products.Add(prod);
            await db.SaveChangesAsync();
            productId = prod.Id;
        }

        // Müşteri yorum ekler (Pending)
        await CreateAndLoginUserAsync($"cust7d_{Guid.NewGuid():N}@seramik.test", "Customer");
        var createResp = await PostWithCsrfAsync($"/api/v1/products/{productId}/reviews", new CreateReviewRequest(
            5,
            "Harika <script>alert(1)</script>",
            "Çok beğendim <b>test</b>"));
        createResp.StatusCode.ShouldBe(HttpStatusCode.Created);
        var created = await createResp.Content.ReadFromJsonAsync<JsonElement>();
        var reviewId = created.GetProperty("id").GetGuid();

        // Onaysızken yayında görünmez
        var beforePublic = await _client.GetFromJsonAsync<List<PublicReviewDto>>($"/api/v1/products/{productId}/reviews");
        beforePublic.ShouldNotBeNull();
        beforePublic.ShouldBeEmpty();

        // Admin onaylar
        await CreateAndLoginUserAsync($"admin7d_{Guid.NewGuid():N}@seramik.test", "Admin");
        var approveResp = await PostWithCsrfAsync($"/api/v1/admin/reviews/{reviewId}/approve", new { });
        approveResp.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        // Onaydan sonra yayında görünür ve HTML temizlenmiştir
        var afterPublic = await _client.GetFromJsonAsync<List<PublicReviewDto>>($"/api/v1/products/{productId}/reviews");
        afterPublic.ShouldNotBeNull();
        afterPublic.Count.ShouldBe(1);
        afterPublic[0].Title.ShouldNotContain("<script>");
        afterPublic[0].Title.ShouldContain("&lt;script&gt;");
    }

    [Fact]
    public async Task Csv_Export_Sanitizes_Formula_Injection_Characters()
    {
        // Unit-level assertion on CSV cell escaper
        AdminReportsController.EscapeCsvCell("=CMD('calc')").ShouldBe("'=CMD('calc')");
        AdminReportsController.EscapeCsvCell("+1+1").ShouldBe("'+1+1");
        AdminReportsController.EscapeCsvCell("-2+3").ShouldBe("'-2+3");
        AdminReportsController.EscapeCsvCell("@SUM(A1)").ShouldBe("'@SUM(A1)");

        // Integration-level assertion on CSV endpoint
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.Orders.Add(new Order
            {
                OrderNumber = $"SRM-{Guid.NewGuid():N}"[..16],
                Status = OrderStatus.Processing,
                ContactEmail = "csv@seramik.test",
                ContactPhone = "+905551112233",
                Subtotal = 100m,
                TotalAmount = 100m,
                Currency = "TRY",
                ShippingFirstName = "=HYPERLINK(\"http://evil\")",
                ShippingLastName = "Test",
                ShippingPhone = "+905551112233",
                ShippingAddressLine1 = "Adres",
                ShippingCity = "İstanbul",
                ShippingDistrict = "Kadıköy",
                BillingFirstName = "Test",
                BillingLastName = "Test",
                BillingPhone = "+905551112233",
                BillingAddressLine1 = "Adres",
                BillingCity = "İstanbul",
                BillingDistrict = "Kadıköy"
            });
            await db.SaveChangesAsync();
        }

        await CreateAndLoginUserAsync($"admin7d_csv_{Guid.NewGuid():N}@seramik.test", "Admin");
        var csvResp = await _client.GetAsync("/api/v1/admin/reports/sales/csv");
        csvResp.StatusCode.ShouldBe(HttpStatusCode.OK);
        var csvText = await csvResp.Content.ReadAsStringAsync();
        csvText.ShouldContain("'=HYPERLINK");
    }

    [Fact]
    public async Task Settings_Cannot_Be_Modified_By_Staff()
    {
        await CreateAndLoginUserAsync($"staff7d_{Guid.NewGuid():N}@seramik.test", "Staff");

        var getResp = await _client.GetAsync("/api/v1/admin/settings");
        getResp.StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        var putResp = await PutWithCsrfAsync("/api/v1/admin/settings", new UpdateSiteSettingsRequest(
            [new SiteSettingItemInput("ShippingCost", "0", null)]));
        putResp.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public void Markdown_Sanitizer_Strips_Script_And_Javascript_Urls()
    {
        var html = MarkdownSanitizer.RenderSafeHtml("# Başlık\n<script>alert(1)</script>\n[Tıkla](javascript:alert(1))");
        html.ShouldNotContain("<script>");
        html.ShouldNotContain("javascript:");
        html.ShouldContain("<h1>Başlık</h1>");
    }
}
