using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Seramik.Application.Modules.Bookings;
using Seramik.Domain.Modules.Bookings;
using Seramik.Domain.Modules.Payments;
using Seramik.Infrastructure.Identity;
using Seramik.Infrastructure.Persistence;
using Shouldly;
using Xunit;

namespace Seramik.IntegrationTests;

public sealed class Phase7cAdminTests : IAsyncLifetime
{
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly Phase5And6WebApplicationFactory _factory;
    private readonly HttpClient _client;

    public Phase7cAdminTests()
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

    [Fact]
    public async Task Session_Cancel_Cancels_Bookings_And_Creates_Refund_Request_For_Paid()
    {
        await CreateAndLoginUserAsync($"admin7c_{Guid.NewGuid():N}@seramik.test", "Admin");

        var slug = $"seramik-atolye-{Guid.NewGuid():N}"[..24];
        var srvResp = await PostWithCsrfAsync("/api/v1/admin/services", new UpsertServiceRequest(
            null,
            BookingPaymentMode.Full,
            null,
            null,
            600m,
            false,
            24,
            6,
            120,
            true,
            0,
            [new ServiceTranslationInput("tr", "Test Atölye", slug, null, null, null)]));
        srvResp.StatusCode.ShouldBe(HttpStatusCode.OK);
        var srv = await srvResp.Content.ReadFromJsonAsync<AdminServiceDetailDto>(JsonOpts);

        var startsAt = DateTimeOffset.UtcNow.AddDays(3);
        var sessResp = await PostWithCsrfAsync("/api/v1/admin/sessions", new CreateCustomSessionRequest(
            srv!.Id, null, startsAt, startsAt.AddHours(2), 6));
        sessResp.StatusCode.ShouldBe(HttpStatusCode.OK);
        var sess = await sessResp.Content.ReadFromJsonAsync<ServiceSessionDto>(JsonOpts);

        Guid bookingId;
        Guid paymentId;
        var customerEmail = $"katilimci_{Guid.NewGuid():N}@seramik.test";
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var booking = new Booking
            {
                ReferenceCode = $"BK-{Guid.NewGuid():N}"[..14],
                SessionId = sess!.Id,
                ContactName = "Deniz Kaya",
                ContactEmail = customerEmail,
                ContactPhone = "+905551112233",
                PriceSnapshot = 600m,
                Currency = "TRY",
                PaymentModeSnapshot = BookingPaymentMode.Full,
                PartySize = 1,
                Status = BookingStatus.Confirmed
            };
            db.Bookings.Add(booking);

            var payment = new Payment
            {
                BookingId = booking.Id,
                Amount = 600m,
                Currency = "TRY",
                Status = PaymentStatus.Paid,
                Provider = "iyzico",
                IyzicoPaymentId = $"IYZ-{Guid.NewGuid():N}"[..14],
                ConversationId = $"CONV-{Guid.NewGuid():N}"[..14],
                PaidAt = DateTimeOffset.UtcNow
            };
            db.Payments.Add(payment);
            await db.SaveChangesAsync();

            booking.PaymentId = payment.Id;
            await db.SaveChangesAsync();

            bookingId = booking.Id;
            paymentId = payment.Id;
        }

        // Seansı iptal et
        var cancelResp = await PostWithCsrfAsync($"/api/v1/admin/sessions/{sess!.Id}/cancel",
            new AdminBookingDecisionRequest("Fırın arızası"));
        cancelResp.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var updatedSession = await db.Sessions.AsNoTracking().FirstAsync(s => s.Id == sess.Id);
            updatedSession.IsActive.ShouldBeFalse();

            var updatedBooking = await db.Bookings.AsNoTracking().FirstAsync(b => b.Id == bookingId);
            updatedBooking.Status.ShouldBe(BookingStatus.CancelledByAdmin);

            var refund = await db.PaymentRefunds.AsNoTracking().FirstOrDefaultAsync(r => r.PaymentId == paymentId);
            refund.ShouldNotBeNull();
            refund.Status.ShouldBe(RefundStatus.Requested);
            refund.Amount.ShouldBe(600m);

            var emailSent = await db.EmailOutboxes.AsNoTracking()
                .AnyAsync(e => e.ToAddress == customerEmail && e.Subject.Contains("Seans İptali"));
            emailSent.ShouldBeTrue();
        }
    }

    [Fact]
    public async Task Staff_Can_Manage_Locations_And_Bookings_With_Audit_Log()
    {
        var staffId = await CreateAndLoginUserAsync($"staff7c_{Guid.NewGuid():N}@seramik.test", "Staff");

        // Staff mekân oluşturabilir
        var locResp = await PostWithCsrfAsync("/api/v1/admin/locations", new UpsertLocationRequest(
            "Kadıköy Atölye", "Moda Cad. 12", "İstanbul", true));
        locResp.StatusCode.ShouldBe(HttpStatusCode.OK);
        var loc = await locResp.Content.ReadFromJsonAsync<LocationDto>(JsonOpts);
        loc.ShouldNotBeNull();

        // Staff randevu listesini görebilir
        var bookingsResp = await _client.GetAsync("/api/v1/admin/bookings");
        bookingsResp.StatusCode.ShouldBe(HttpStatusCode.OK);

        // AuditLog kaydı oluşmuş olmalı
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var audit = await db.AuditLogs.AsNoTracking()
            .FirstOrDefaultAsync(a => a.EntityType == "Location" && a.EntityId == loc.Id.ToString());
        audit.ShouldNotBeNull();
        audit.ActorId.ShouldBe(staffId);
        audit.Action.ShouldBe("Create");
    }
}
