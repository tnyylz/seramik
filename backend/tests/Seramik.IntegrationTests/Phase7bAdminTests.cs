using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Seramik.Application.Modules.Admin;
using Seramik.Domain.Modules.Orders;
using Seramik.Domain.Modules.Payments;
using Seramik.Infrastructure.Identity;
using Seramik.Infrastructure.Persistence;
using Shouldly;
using Xunit;

namespace Seramik.IntegrationTests;

public sealed class Phase7bAdminTests : IAsyncLifetime
{
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly Phase5And6WebApplicationFactory _factory;
    private readonly HttpClient _client;

    public Phase7bAdminTests()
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

    private async Task<Guid> CreateAndLoginUserAsync(string email, string role)
    {
        using var scope = _factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<ApplicationRole>>();

        if (!await roleManager.RoleExistsAsync(role))
        {
            await roleManager.CreateAsync(new ApplicationRole { Name = role });
        }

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

    private async Task<(Guid orderId, Guid paymentId, Guid refundId, string email)> SeedOrderWithRefundAsync(
        decimal paymentAmount,
        decimal refundAmount,
        OrderStatus orderStatus = OrderStatus.Processing)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var email = $"musteri_{Guid.NewGuid():N}@seramik.test";

        var order = new Order
        {
            OrderNumber = $"SRM-{Guid.NewGuid():N}"[..16],
            Status = orderStatus,
            ContactEmail = email,
            ContactPhone = "+905551112233",
            Subtotal = paymentAmount,
            TotalAmount = paymentAmount,
            Currency = "TRY",
            ShippingFirstName = "Ayşe",
            ShippingLastName = "Yılmaz",
            ShippingPhone = "+905551112233",
            ShippingAddressLine1 = "Moda Cad. No:1",
            ShippingCity = "İstanbul",
            ShippingDistrict = "Kadıköy",
            BillingFirstName = "Ayşe",
            BillingLastName = "Yılmaz",
            BillingPhone = "+905551112233",
            BillingAddressLine1 = "Moda Cad. No:1",
            BillingCity = "İstanbul",
            BillingDistrict = "Kadıköy"
        };
        db.Orders.Add(order);

        var payment = new Payment
        {
            OrderId = order.Id,
            Amount = paymentAmount,
            Currency = "TRY",
            Status = PaymentStatus.Paid,
            Provider = "iyzico",
            IyzicoPaymentId = $"IYZ-{Guid.NewGuid():N}"[..16],
            ConversationId = $"CONV-{Guid.NewGuid():N}"[..16],
            PaidAt = DateTimeOffset.UtcNow
        };
        db.Payments.Add(payment);

        var refund = new PaymentRefund
        {
            PaymentId = payment.Id,
            Amount = refundAmount,
            Status = RefundStatus.Requested,
            Reason = "Müşteri talebi"
        };
        db.PaymentRefunds.Add(refund);

        await db.SaveChangesAsync();
        return (order.Id, payment.Id, refund.Id, email);
    }

    [Fact]
    public async Task Staff_Cannot_Approve_Refund_Or_View_PaymentEvents()
    {
        await CreateAndLoginUserAsync($"staff7b_{Guid.NewGuid():N}@seramik.test", "Staff");
        var (_, paymentId, refundId, _) = await SeedOrderWithRefundAsync(500m, 500m);

        var refundListResp = await _client.GetAsync("/api/v1/admin/payments/refunds");
        refundListResp.StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        var approveResp = await PostWithCsrfAsync($"/api/v1/admin/payments/refunds/{refundId}/approve", new { });
        approveResp.StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        var eventsResp = await _client.GetAsync($"/api/v1/admin/payments/{paymentId}/events");
        eventsResp.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Refund_Exceeding_Payment_Ceiling_Is_Rejected()
    {
        await CreateAndLoginUserAsync($"admin7b_ceil_{Guid.NewGuid():N}@seramik.test", "Admin");
        var (_, paymentId, refundId, _) = await SeedOrderWithRefundAsync(300m, 350m);

        var resp = await PostWithCsrfAsync($"/api/v1/admin/payments/refunds/{refundId}/approve", new { });
        resp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var refund = await db.PaymentRefunds.AsNoTracking().FirstAsync(r => r.Id == refundId);
        refund.Status.ShouldBe(RefundStatus.Requested);
        var payment = await db.Payments.AsNoTracking().FirstAsync(p => p.Id == paymentId);
        payment.Status.ShouldBe(PaymentStatus.Paid);
    }

    [Fact]
    public async Task Double_Refund_Approval_Is_Idempotent_And_Calls_Gateway_Once()
    {
        await CreateAndLoginUserAsync($"admin7b_idem_{Guid.NewGuid():N}@seramik.test", "Admin");
        var (_, paymentId, refundId, email) = await SeedOrderWithRefundAsync(400m, 400m);

        var first = await PostWithCsrfAsync($"/api/v1/admin/payments/refunds/{refundId}/approve", new { });
        first.StatusCode.ShouldBe(HttpStatusCode.OK);
        var firstDto = await first.Content.ReadFromJsonAsync<AdminRefundActionResultDto>(JsonOpts);
        firstDto.ShouldNotBeNull();
        firstDto.Status.ShouldBe(RefundStatus.Success);
        firstDto.PaymentStatus.ShouldBe(PaymentStatus.Refunded);

        var second = await PostWithCsrfAsync($"/api/v1/admin/payments/refunds/{refundId}/approve", new { });
        second.StatusCode.ShouldBe(HttpStatusCode.OK);
        var secondDto = await second.Content.ReadFromJsonAsync<AdminRefundActionResultDto>(JsonOpts);
        secondDto.ShouldNotBeNull();
        secondDto.IyzicoRefundReference.ShouldBe(firstDto.IyzicoRefundReference);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var eventCount = await db.PaymentEvents.CountAsync(e => e.PaymentId == paymentId && e.EventType == "RefundSucceeded");
        eventCount.ShouldBe(1);

        var emailCount = await db.EmailOutboxes.CountAsync(e => e.ToAddress == email && e.Subject.Contains("İade"));
        emailCount.ShouldBe(1);
    }

    [Fact]
    public async Task Invalid_Order_Status_Transition_Is_Rejected()
    {
        await CreateAndLoginUserAsync($"admin7b_ord_{Guid.NewGuid():N}@seramik.test", "Admin");
        var (orderId, _, _, _) = await SeedOrderWithRefundAsync(250m, 250m, OrderStatus.Processing);

        // Processing -> Delivered doğrudan geçemez (Shipped üzerinden geçmeli)
        var invalidResp = await PostWithCsrfAsync($"/api/v1/admin/orders/{orderId}/status", new UpdateAdminOrderStatusRequest(
            OrderStatus.Delivered,
            "Geçersiz geçiş denemesi"));
        invalidResp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }
}
