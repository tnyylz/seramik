using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Seramik.Application.Modules.Admin;
using Seramik.Application.Modules.Catalog;
using Seramik.Domain.Modules.Catalog;
using Seramik.Infrastructure.Identity;
using Seramik.Infrastructure.Persistence;
using Shouldly;
using Xunit;

namespace Seramik.IntegrationTests;

public sealed class Phase7aAdminTests : IAsyncLifetime
{
    private readonly Phase5And6WebApplicationFactory _factory;
    private readonly HttpClient _client;

    public Phase7aAdminTests()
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
        using var req = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = JsonContent.Create(body)
        };
        req.Headers.Add("X-XSRF-TOKEN", csrf);
        return await _client.SendAsync(req);
    }

    private async Task<HttpResponseMessage> PutWithCsrfAsync<T>(string url, T body)
    {
        var csrf = await GetCsrfTokenAsync();
        using var req = new HttpRequestMessage(HttpMethod.Put, url)
        {
            Content = JsonContent.Create(body)
        };
        req.Headers.Add("X-XSRF-TOKEN", csrf);
        return await _client.SendAsync(req);
    }

    private async Task<HttpResponseMessage> DeleteWithCsrfAsync(string url)
    {
        var csrf = await GetCsrfTokenAsync();
        using var req = new HttpRequestMessage(HttpMethod.Delete, url);
        req.Headers.Add("X-XSRF-TOKEN", csrf);
        return await _client.SendAsync(req);
    }

    private async Task<Guid> CreateAndLoginUserAsync(string email, string role)
    {
        using var scope = _factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<ApplicationRole>>();

        if (!await roleManager.RoleExistsAsync(role))
        {
            await roleManager.CreateAsync(new ApplicationRole { Name = role });
        }

        var user = await userManager.FindByEmailAsync(email);
        if (user is null)
        {
            user = new ApplicationUser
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
        }

        var loginResp = await PostWithCsrfAsync("/api/v1/auth/login", new
        {
            email,
            password = "Seramik123!"
        });
        loginResp.StatusCode.ShouldBe(HttpStatusCode.OK);
        return user.Id;
    }

    [Fact]
    public async Task Staff_Cannot_Access_AdminOnly_Endpoints_But_Can_Access_Dashboard()
    {
        var staffEmail = $"staff_{Guid.NewGuid():N}@seramik.test";
        await CreateAndLoginUserAsync(staffEmail, "Staff");

        // Admin-only endpoint: admin user anonymize
        var forbiddenResp = await PostWithCsrfAsync($"/api/v1/admin/users/{Guid.NewGuid()}/anonymize", new { });
        forbiddenResp.StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        // Admin+Staff endpoint: dashboard
        var dashResp = await _client.GetAsync("/api/v1/admin/dashboard");
        dashResp.StatusCode.ShouldBe(HttpStatusCode.OK);
        var dash = await dashResp.Content.ReadFromJsonAsync<AdminDashboardDto>();
        dash.ShouldNotBeNull();
    }

    [Fact]
    public async Task Product_Crud_And_Stock_Adjustment_Write_Audit_Logs()
    {
        var adminEmail = $"admin_{Guid.NewGuid():N}@seramik.test";
        var adminId = await CreateAndLoginUserAsync(adminEmail, "Admin");

        var slugSuffix = Guid.NewGuid().ToString("N")[..8];

        // 1. Create Category
        var catResp = await PostWithCsrfAsync("/api/v1/admin/categories", new UpsertCategoryRequest(
            null,
            null,
            1,
            true,
            [new TranslationInputDto("tr", $"Test Kategori {slugSuffix}", $"test-kat-{slugSuffix}", null, null, null)]));
        catResp.StatusCode.ShouldBe(HttpStatusCode.Created);
        var catJson = await catResp.Content.ReadFromJsonAsync<JsonElement>();
        var categoryId = catJson.GetProperty("id").GetGuid();

        // 2. Create Product
        var prodResp = await PostWithCsrfAsync("/api/v1/admin/products", new UpsertProductRequest(
            categoryId,
            ProductType.Multiple,
            false,
            null,
            450m,
            "TRY",
            1,
            true,
            5,
            [new TranslationInputDto("tr", $"El Yapımı Kupa {slugSuffix}", $"el-yapimi-kupa-{slugSuffix}", "Açıklama", null, null)],
            null,
            null));
        prodResp.StatusCode.ShouldBe(HttpStatusCode.Created);
        var prodJson = await prodResp.Content.ReadFromJsonAsync<JsonElement>();
        var productId = prodJson.GetProperty("id").GetGuid();

        // 3. Update Product
        var updateResp = await PutWithCsrfAsync($"/api/v1/admin/products/{productId}", new UpsertProductRequest(
            categoryId,
            ProductType.Multiple,
            false,
            null,
            520m,
            "TRY",
            2,
            true,
            5,
            [new TranslationInputDto("tr", $"El Yapımı Kupa Güncel {slugSuffix}", $"el-yapimi-kupa-{slugSuffix}", "Yeni açıklama", null, null)],
            null,
            null));
        updateResp.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        // 4. Adjust Stock (Note required)
        var stockResp = await PutWithCsrfAsync("/api/v1/admin/stock", new AdjustStockRequest(
            productId,
            null,
            3,
            "Fırından yeni parti girişi"));
        stockResp.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        // 5. Delete Product (soft delete)
        var deleteResp = await DeleteWithCsrfAsync($"/api/v1/admin/products/{productId}");
        deleteResp.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        // Verify AuditLogs & StockMovement
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var productAudits = await db.AuditLogs.AsNoTracking()
            .Where(a => a.EntityType == "Product" && a.EntityId == productId.ToString())
            .OrderBy(a => a.CreatedAt)
            .ToListAsync();

        productAudits.Select(a => a.Action).ShouldBe(["Create", "Update", "Delete"]);
        productAudits.ShouldAllBe(a => a.ActorId == adminId);
        productAudits.ShouldAllBe(a => a.ActorEmail != null && a.ActorEmail.Contains("***"));

        var stockAudit = await db.AuditLogs.AsNoTracking()
            .FirstOrDefaultAsync(a => a.EntityType == "StockItem" && a.EntityId == productId.ToString() && a.Action == "AdjustStock");
        stockAudit.ShouldNotBeNull();

        var movement = await db.StockMovements.AsNoTracking()
            .FirstOrDefaultAsync(m => m.StockItem.ProductId == productId && m.Note == "Fırından yeni parti girişi");
        movement.ShouldNotBeNull();
        movement.Quantity.ShouldBe(3);
    }
}
