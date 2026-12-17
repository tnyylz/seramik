using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Web;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Seramik.Application.Modules.Identity;
using Seramik.Domain.Modules.Bookings;
using Seramik.Domain.Modules.Identity;
using Seramik.Domain.Modules.Orders;
using Seramik.Domain.Modules.Reviews;
using Seramik.Infrastructure.Identity;
using Seramik.Infrastructure.Persistence;
using Shouldly;
using Xunit;

namespace Seramik.IntegrationTests;

public class AuthIntegrationTests
{
    private static async Task<string> FetchCsrfTokenAsync(HttpClient client)
    {
        var res = await client.GetAsync("/api/v1/auth/csrf");
        if (!res.IsSuccessStatusCode)
        {
            var errBody = await res.Content.ReadAsStringAsync();
            throw new Exception($"CSRF failed ({(int)res.StatusCode}): {errBody}");
        }
        var doc = await res.Content.ReadFromJsonAsync<JsonElement>();
        return doc.GetProperty("token").GetString()!;
    }

    private static async Task<HttpResponseMessage> PostWithCsrfAsync<T>(HttpClient client, string url, T body)
    {
        var token = await FetchCsrfTokenAsync(client);
        using var req = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = JsonContent.Create(body)
        };
        req.Headers.Add("X-XSRF-TOKEN", token);
        return await client.SendAsync(req);
    }

    [Fact]
    public async Task Register_ConfirmEmail_Login_Me_FullFlow_Succeeds()
    {
        using var factory = new AuthWebApplicationFactory();
        using var client = factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
        {
            HandleCookies = true
        });

        var email = $"test_{Guid.NewGuid():N}@example.com";
        const string password = "Strong!Password123";

        // 1. Kayıt
        var regRes = await PostWithCsrfAsync(client, "/api/v1/auth/register",
            new RegisterRequest(email, password, "Ayşe", "Yılmaz", "tr"));
        regRes.StatusCode.ShouldBe(HttpStatusCode.OK);

        // 2. Onaysız e-posta ile giriş reddedilir
        var unconfirmedLogin = await PostWithCsrfAsync(client, "/api/v1/auth/login",
            new LoginRequest(email, password));
        unconfirmedLogin.StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        // 3. EmailOutbox'tan token'ı al ve onayla
        string userId;
        string confirmToken;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var outbox = await db.EmailOutboxes
                .OrderByDescending(e => e.CreatedAt)
                .FirstAsync(e => e.ToAddress == email);

            var uri = new Uri(outbox.PlainTextBody!);
            var qs = HttpUtility.ParseQueryString(uri.Query);
            userId = qs["userId"]!;
            confirmToken = qs["token"]!;
        }

        var confirmRes = await PostWithCsrfAsync(client, "/api/v1/auth/confirm-email",
            new ConfirmEmailRequest(userId, confirmToken));
        confirmRes.StatusCode.ShouldBe(HttpStatusCode.OK);

        // 4. Onay sonrası giriş başarılı
        var loginRes = await PostWithCsrfAsync(client, "/api/v1/auth/login",
            new LoginRequest(email, password));
        loginRes.StatusCode.ShouldBe(HttpStatusCode.OK);

        var loginDto = await loginRes.Content.ReadFromJsonAsync<LoginResultDto>();
        loginDto.ShouldNotBeNull();
        loginDto.Succeeded.ShouldBeTrue();

        // 5. /me oturumu doğrular
        var meRes = await client.GetFromJsonAsync<MeResponse>("/api/v1/auth/me");
        meRes.ShouldNotBeNull();
        meRes.Authenticated.ShouldBeTrue();
        meRes.User!.Email.ShouldBe(email);
    }

    [Fact]
    public async Task Login_RepeatedWrongPassword_LocksOutAccount()
    {
        using var factory = new AuthWebApplicationFactory();
        using var client = factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
        {
            HandleCookies = true
        });

        var email = $"lock_{Guid.NewGuid():N}@example.com";
        const string password = "Strong!Password123";

        using (var scope = factory.Services.CreateScope())
        {
            var um = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var user = new ApplicationUser
            {
                UserName = email,
                Email = email,
                FirstName = "Test",
                LastName = "Lock",
                EmailConfirmed = true
            };
            (await um.CreateAsync(user, password)).Succeeded.ShouldBeTrue();
            await um.AddToRoleAsync(user, "Customer");
        }

        // 5 yanlış deneme → 5. denemede hesap kilitlenir (423 Locked)
        HttpResponseMessage? lastRes = null;
        for (var i = 0; i < 5; i++)
        {
            lastRes = await PostWithCsrfAsync(client, "/api/v1/auth/login",
                new LoginRequest(email, "Wrong!Pass123"));
        }

        lastRes.ShouldNotBeNull();
        lastRes.StatusCode.ShouldBe(HttpStatusCode.Locked);
    }

    [Fact]
    public async Task AdminWithoutTwoFactor_BlockedFromAdminEndpoints_AllowedOn2faSetup()
    {
        using var factory = new AuthWebApplicationFactory();
        using var client = factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
        {
            HandleCookies = true
        });

        var adminEmail = $"admin2fa_{Guid.NewGuid():N}@example.com";
        const string password = "Admin!Password123";

        using (var scope = factory.Services.CreateScope())
        {
            var um = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var admin = new ApplicationUser
            {
                UserName = adminEmail,
                Email = adminEmail,
                FirstName = "Admin",
                LastName = "No2FA",
                EmailConfirmed = true,
                TwoFactorEnabled = false
            };
            (await um.CreateAsync(admin, password)).Succeeded.ShouldBeTrue();
            await um.AddToRoleAsync(admin, "Admin");
        }

        var loginRes = await PostWithCsrfAsync(client, "/api/v1/auth/login",
            new LoginRequest(adminEmail, password));
        loginRes.StatusCode.ShouldBe(HttpStatusCode.OK);
        var loginDto = await loginRes.Content.ReadFromJsonAsync<LoginResultDto>();
        loginDto!.RequiresTwoFactorSetup.ShouldBeTrue();

        // 2FA kurmadan admin endpoint'ine erişemez (403)
        var adminRes = await PostWithCsrfAsync(client, "/api/v1/admin/categories", new { });
        adminRes.StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        // 2FA kurulum endpoint'ine erişebilir (200)
        var setupRes = await client.GetAsync("/api/v1/auth/2fa/setup");
        setupRes.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Idor_UserCannotAccessAnotherUsersOrder()
    {
        using var factory = new AuthWebApplicationFactory();
        using var clientA = factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
        {
            HandleCookies = true
        });

        var emailA = $"userA_{Guid.NewGuid():N}@example.com";
        const string password = "Strong!Password123";
        Guid orderBId;

        using (var scope = factory.Services.CreateScope())
        {
            var um = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var userA = new ApplicationUser { UserName = emailA, Email = emailA, FirstName = "A", LastName = "User", EmailConfirmed = true };
            var userB = new ApplicationUser { UserName = $"b_{Guid.NewGuid():N}@example.com", Email = $"b_{Guid.NewGuid():N}@example.com", FirstName = "B", LastName = "User", EmailConfirmed = true };
            await um.CreateAsync(userA, password);
            await um.AddToRoleAsync(userA, "Customer");
            await um.CreateAsync(userB, password);
            await um.AddToRoleAsync(userB, "Customer");

            var orderB = new Order
            {
                UserId = userB.Id,
                OrderNumber = "ORD-IDOR-" + Guid.NewGuid().ToString("N")[..6],
                ContactEmail = userB.Email!,
                ContactPhone = "5550000000",
                Subtotal = 250m,
                TotalAmount = 250m,
                Currency = "TRY"
            };
            db.Orders.Add(orderB);
            await db.SaveChangesAsync();
            orderBId = orderB.Id;
        }

        var loginRes = await PostWithCsrfAsync(clientA, "/api/v1/auth/login",
            new LoginRequest(emailA, password));
        loginRes.StatusCode.ShouldBe(HttpStatusCode.OK);

        // Kullanıcı A, Kullanıcı B'nin siparişine erişemez
        var idorRes = await clientA.GetAsync($"/api/v1/account/orders/{orderBId}");
        idorRes.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task AnonymizeUser_ClearsPersonalData_KeepsOrdersAndConsents()
    {
        using var factory = new AuthWebApplicationFactory();
        Guid userId;
        Guid orderId;
        Guid consentId;

        using (var scope = factory.Services.CreateScope())
        {
            var um = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var anonService = scope.ServiceProvider.GetRequiredService<IUserAnonymizationService>();

            var email = $"kvkk_{Guid.NewGuid():N}@example.com";
            var user = new ApplicationUser
            {
                UserName = email,
                Email = email,
                FirstName = "Mehmet",
                LastName = "Demir",
                PhoneNumber = "05321234567",
                EmailConfirmed = true
            };
            (await um.CreateAsync(user, "Strong!Password123")).Succeeded.ShouldBeTrue();
            userId = user.Id;

            db.Addresses.Add(new Address
            {
                UserId = userId,
                FirstName = "Mehmet",
                LastName = "Demir",
                Phone = "05321234567",
                AddressLine1 = "Moda Cad. No:5",
                City = "İstanbul",
                District = "Kadıköy"
            });

            var consent = new ConsentRecord
            {
                UserId = userId,
                ConsentType = ConsentType.Kvkk,
                ConsentVersion = "1.0",
                IsGranted = true,
                IpAddress = "10.0.0.1"
            };
            db.ConsentRecords.Add(consent);

            var order = new Order
            {
                UserId = userId,
                OrderNumber = "ORD-KVKK-" + Guid.NewGuid().ToString("N")[..6],
                ContactEmail = email,
                ContactPhone = "05321234567",
                Subtotal = 100m,
                TotalAmount = 100m,
                Currency = "TRY"
            };
            db.Orders.Add(order);

            var review = new Review
            {
                ProductId = Guid.CreateVersion7(),
                UserId = userId,
                Rating = 5,
                Body = "Çok güzel",
                DisplayName = "Mehmet D."
            };
            db.Reviews.Add(review);

            await db.SaveChangesAsync();
            orderId = order.Id;
            consentId = consent.Id;

            await anonService.AnonymizeUserAsync(userId, userId, "127.0.0.1");
        }

        using (var verifyScope = factory.Services.CreateScope())
        {
            var db = verifyScope.ServiceProvider.GetRequiredService<AppDbContext>();
            var u = await db.Users.FirstAsync(x => x.Id == userId);
            u.IsDeleted.ShouldBeTrue();
            u.FirstName.ShouldBe("KVKK");
            u.LastName.ShouldBe("ANONİM");
            u.Email.ShouldStartWith("deleted_");
            u.PhoneNumber.ShouldBeNull();

            (await db.Addresses.IgnoreQueryFilters().AnyAsync(a => a.UserId == userId)).ShouldBeFalse();
            (await db.Reviews.IgnoreQueryFilters().FirstAsync(r => r.UserId == userId)).DisplayName.ShouldBe("Anonim");
            (await db.Orders.AnyAsync(o => o.Id == orderId)).ShouldBeTrue();
            (await db.ConsentRecords.AnyAsync(c => c.Id == consentId)).ShouldBeTrue();
        }
    }

    [Fact]
    public async Task AuthEndpoint_ExceedingRateLimit_Returns429TooManyRequests()
    {
        using var factory = new AuthWebApplicationFactory(rateLimitPermitCount: 3);
        using var client = factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
        {
            HandleCookies = true
        });

        for (var i = 0; i < 3; i++)
        {
            var res = await PostWithCsrfAsync(client, "/api/v1/auth/forgot-password",
                new ForgotPasswordRequest($"rl_{i}@example.com", "tr"));
            res.StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        var blocked = await PostWithCsrfAsync(client, "/api/v1/auth/forgot-password",
            new ForgotPasswordRequest("rl_4@example.com", "tr"));
        blocked.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
    }
}
