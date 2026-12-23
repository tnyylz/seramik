using System.Net;
using System.Net.Http.Headers;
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
using Seramik.Application.Modules.Bookings;
using Seramik.Application.Modules.CustomOrders;
using Seramik.Application.Modules.Identity;
using Seramik.Application.Modules.Payments;
using Seramik.Domain.Modules.Bookings;
using Seramik.Domain.Modules.CustomOrders;
using Seramik.Domain.Modules.Orders;
using Seramik.Domain.Modules.Payments;
using Seramik.Infrastructure.Identity;
using Seramik.Infrastructure.Persistence;
using Shouldly;
using SkiaSharp;
using Xunit;

namespace Seramik.IntegrationTests;

public sealed class Phase5And6WebApplicationFactory : WebApplicationFactory<Program>, IDisposable
{
    private readonly string _tempRoot;
    public string StorageRoot => Path.Combine(_tempRoot, "uploads");
    public FakePaymentGateway FakeGateway { get; } = new();

    public Phase5And6WebApplicationFactory()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), "seramik_p56_test_" + Guid.NewGuid().ToString("N"));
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
                ["Storage:RootPath"] = StorageRoot,
                ["Email:FileOutputPath"] = Path.Combine(_tempRoot, "mail"),
                ["Auth:RequireAdminTwoFactor"] = "false",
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

public class Phase5And6Tests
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

    private static async Task<Guid> CreateAndLoginUserAsync(
        Phase5And6WebApplicationFactory factory,
        HttpClient client,
        string role)
    {
        var email = $"{role.ToLowerInvariant()}_{Guid.NewGuid():N}@test.local";
        const string password = "TestPassword123!";
        Guid userId;

        using (var scope = factory.Services.CreateScope())
        {
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var user = new ApplicationUser
            {
                UserName = email,
                Email = email,
                FirstName = role,
                LastName = "Tester",
                EmailConfirmed = true,
                PhoneNumber = "+905321112233"
            };
            var cr = await userManager.CreateAsync(user, password);
            cr.Succeeded.ShouldBeTrue();
            await userManager.AddToRoleAsync(user, role);
            userId = user.Id;
        }

        var loginRes = await PostCsrfAsync(client, "/api/v1/auth/login", new LoginRequest(email, password, false));
        loginRes.StatusCode.ShouldBe(HttpStatusCode.OK);
        return userId;
    }

    private static byte[] CreateValidPngBytes()
    {
        using var bitmap = new SKBitmap(200, 200);
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(SKColors.DarkCyan);
        }
        using var img = SKImage.FromBitmap(bitmap);
        using var encoded = img.Encode(SKEncodedImageFormat.Png, 100);
        return encoded.ToArray();
    }

    private static async Task<(Guid locationId, Guid serviceId, Guid sessionId)> SeedWorkshopAsync(
        IServiceProvider sp,
        BookingPaymentMode paymentMode,
        decimal price,
        int capacity,
        DateTimeOffset startsAtUtc,
        bool requiresApproval = false,
        int cancellationHours = 24,
        DepositType? depositType = null,
        decimal? depositAmount = null)
    {
        using var scope = sp.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var loc = new Location
        {
            Name = "Test Atölye " + Guid.NewGuid().ToString("N")[..5],
            Address = "Moda Cad. 10",
            City = "İstanbul",
            IsActive = true
        };
        db.Locations.Add(loc);

        var slug = "test-atolye-" + Guid.NewGuid().ToString("N")[..6];
        var srv = new Service
        {
            LocationId = loc.Id,
            PaymentMode = paymentMode,
            DepositType = depositType,
            DepositAmount = depositAmount,
            Price = price,
            Currency = "TRY",
            RequiresApproval = requiresApproval,
            CancellationHours = cancellationHours,
            DefaultCapacity = capacity,
            DurationMinutes = 120,
            IsActive = true
        };
        srv.Translations.Add(new ServiceTranslation
        {
            Locale = "tr",
            Name = "Test Seramik Atölyesi",
            Slug = slug,
            Description = "Test açıklaması"
        });
        db.Services.Add(srv);

        var ses = new Session
        {
            ServiceId = srv.Id,
            LocationId = loc.Id,
            StartsAt = startsAtUtc,
            EndsAt = startsAtUtc.AddHours(2),
            Capacity = capacity,
            BookedCount = 0,
            IsActive = true
        };
        db.Sessions.Add(ses);
        await db.SaveChangesAsync();

        return (loc.Id, srv.Id, ses.Id);
    }

    // ─────────────────────────────────────────────────────────────────────────
    // FAZ 5 TESTLERİ: Özel Sipariş
    // ─────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task CustomOrderAttachment_IsPrivate_BlockedFromOtherUserAndMedia_AndDeletedOnAnonymize()
    {
        using var factory = new Phase5And6WebApplicationFactory();
        using var ownerClient = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });
        using var otherClient = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });

        var ownerId = await CreateAndLoginUserAsync(factory, ownerClient, "Customer");
        await CreateAndLoginUserAsync(factory, otherClient, "Customer");

        var csrf = await FetchCsrfAsync(ownerClient);
        using var form = new MultipartFormDataContent();
        form.Add(new StringContent("El yapımı özel yemek takımı talebi, mat yeşil sır"), "description");
        var imgContent = new ByteArrayContent(CreateValidPngBytes());
        imgContent.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        form.Add(imgContent, "files", "ref1.png");

        using var req = new HttpRequestMessage(HttpMethod.Post, "/api/v1/custom-orders") { Content = form };
        req.Headers.Add("X-XSRF-TOKEN", csrf);
        var createRes = await ownerClient.SendAsync(req);
        createRes.StatusCode.ShouldBe(HttpStatusCode.Created);

        var detail = await createRes.Content.ReadFromJsonAsync<CustomOrderDetailDto>(JsonOpts);
        detail.ShouldNotBeNull();
        detail.Attachments.Count.ShouldBe(1);
        var attId = detail.Attachments[0].Id;

        // Sahibi kendi ekini okuyabilir -> 200 OK (image/webp)
        var ownerAttRes = await ownerClient.GetAsync($"/api/v1/custom-orders/{detail.Id}/attachments/{attId}");
        ownerAttRes.StatusCode.ShouldBe(HttpStatusCode.OK);
        ownerAttRes.Content.Headers.ContentType!.MediaType.ShouldBe("image/webp");

        // Başka kullanıcı detaya veya eke erişemez (IDOR -> 404)
        var otherDetailRes = await otherClient.GetAsync($"/api/v1/custom-orders/{detail.Id}");
        otherDetailRes.StatusCode.ShouldBe(HttpStatusCode.NotFound);

        var otherAttRes = await otherClient.GetAsync($"/api/v1/custom-orders/{detail.Id}/attachments/{attId}");
        otherAttRes.StatusCode.ShouldBe(HttpStatusCode.NotFound);

        // /media altından özel ek dosyasına erişilemez
        string storageKey;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            storageKey = await db.CustomOrderAttachments
                .Where(a => a.Id == attId)
                .Select(a => a.StorageKey)
                .FirstAsync();
        }
        storageKey.ShouldStartWith("private/custom-orders/");
        var fullDiskPath = Path.Combine(factory.StorageRoot, storageKey.Replace('/', Path.DirectorySeparatorChar));
        File.Exists(fullDiskPath).ShouldBeTrue();

        var mediaRes1 = await otherClient.GetAsync($"/media/{storageKey}");
        mediaRes1.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        var mediaRes2 = await otherClient.GetAsync($"/media/{storageKey.Replace("private/", string.Empty)}");
        mediaRes2.StatusCode.ShouldBe(HttpStatusCode.NotFound);

        // KVKK AnonymizeUser çalıştırıldığında ek dosya diskten silinir
        using (var scope = factory.Services.CreateScope())
        {
            var anon = scope.ServiceProvider.GetRequiredService<IUserAnonymizationService>();
            await anon.AnonymizeUserAsync(ownerId, ownerId, "127.0.0.1");
        }
        File.Exists(fullDiskPath).ShouldBeFalse();
    }

    [Fact]
    public async Task CustomOrder_InvalidTransitionRejected_ExpiredQuoteRejected_AcceptedQuoteCreatesOrderAndMarksPaid()
    {
        using var factory = new Phase5And6WebApplicationFactory();
        using var customerClient = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true, AllowAutoRedirect = false });
        using var adminClient = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });

        await CreateAndLoginUserAsync(factory, customerClient, "Customer");
        await CreateAndLoginUserAsync(factory, adminClient, "Admin");

        // Müşteri talep oluşturur
        var csrf = await FetchCsrfAsync(customerClient);
        using var form = new MultipartFormDataContent();
        form.Add(new StringContent("6 kişilik özel tasarım kahvaltı seti istiyorum."), "description");
        using var req = new HttpRequestMessage(HttpMethod.Post, "/api/v1/custom-orders") { Content = form };
        req.Headers.Add("X-XSRF-TOKEN", csrf);
        var createRes = await customerClient.SendAsync(req);
        createRes.StatusCode.ShouldBe(HttpStatusCode.Created);
        var detail = await createRes.Content.ReadFromJsonAsync<CustomOrderDetailDto>(JsonOpts);

        // Geçersiz durum geçişi: PendingReview -> Completed reddedilir (400)
        var badTransition = await PostCsrfAsync(
            adminClient,
            $"/api/v1/admin/custom-orders/{detail!.Id}/status",
            new UpdateCustomOrderStatusRequest(CustomOrderStatus.Completed, "Geçersiz geçiş"));
        badTransition.StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        // Admin teklif verir
        var quoteRes = await PostCsrfAsync(
            adminClient,
            $"/api/v1/admin/custom-orders/{detail.Id}/quotes",
            new CreateCustomOrderQuoteDto(2400m, 21, DateTimeOffset.UtcNow.AddDays(5), "İlk teklif"));
        quoteRes.StatusCode.ShouldBe(HttpStatusCode.OK);
        var quoted = await quoteRes.Content.ReadFromJsonAsync<CustomOrderDetailDto>(JsonOpts);
        var expiredQuoteId = quoted!.Quotes[0].Id;

        // Teklifin süresini geçmişe çek -> müşteri kabul etmeye çalıştığında reddedilir (400)
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.CustomOrderQuotes
                .Where(q => q.Id == expiredQuoteId)
                .ExecuteUpdateAsync(s => s.SetProperty(q => q.ValidUntil, DateTimeOffset.UtcNow.AddMinutes(-5)));
        }

        var acceptExpiredRes = await PostCsrfAsync(
            customerClient,
            $"/api/v1/custom-orders/{detail.Id}/quotes/{expiredQuoteId}/accept",
            new AcceptCustomOrderQuoteRequest(null, "tr"));
        acceptExpiredRes.StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        // Admin teklifi revize eder (geçerli yeni teklif)
        var reviseToken = await FetchCsrfAsync(adminClient);
        using var reviseReq = new HttpRequestMessage(HttpMethod.Put, $"/api/v1/admin/custom-orders/{detail.Id}/quotes/revise")
        {
            Content = JsonContent.Create(new CreateCustomOrderQuoteDto(2500m, 14, DateTimeOffset.UtcNow.AddDays(7), "Revize teklif"))
        };
        reviseReq.Headers.Add("X-XSRF-TOKEN", reviseToken);
        var reviseRes = await adminClient.SendAsync(reviseReq);
        reviseRes.StatusCode.ShouldBe(HttpStatusCode.OK);
        var revised = await reviseRes.Content.ReadFromJsonAsync<CustomOrderDetailDto>(JsonOpts);
        var validQuote = revised!.Quotes.First(q => q.Status == QuoteStatus.Sent);

        // Müşteri geçerli teklifi onaylar -> Order(PendingPayment) oluşur, stok rezervasyonu olmaz
        var acceptRes = await PostCsrfAsync(
            customerClient,
            $"/api/v1/custom-orders/{detail.Id}/quotes/{validQuote.Id}/accept",
            new AcceptCustomOrderQuoteRequest(null, "tr"));
        acceptRes.StatusCode.ShouldBe(HttpStatusCode.OK);
        var accepted = await acceptRes.Content.ReadFromJsonAsync<AcceptCustomOrderQuoteResponse>(JsonOpts);
        accepted!.OrderNumber.ShouldStartWith("SRM-");

        // iyzico ödeme başlat + callback doğrula -> CustomOrderRequest otomatik Paid olur
        var initRes = await PostCsrfAsync(customerClient, "/api/v1/payments/iyzico/initialize",
            new InitializeIyzicoRequest(accepted.OrderNumber, null, "tr"));
        initRes.StatusCode.ShouldBe(HttpStatusCode.OK);
        var initDto = await initRes.Content.ReadFromJsonAsync<InitializeIyzicoResponse>(JsonOpts);

        factory.FakeGateway.OnRetrieve = (_, convId) => new GatewayRetrieveResult(
            true, "SUCCESS", "iyzi-custom-" + Guid.NewGuid().ToString("N")[..8], convId, 2500m, "TRY", null, "{}");

        var cb = await customerClient.PostAsync("/api/v1/payments/iyzico/callback",
            new FormUrlEncodedContent(new Dictionary<string, string> { ["token"] = initDto!.Token }));
        cb.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        cb.Headers.Location!.ToString().ShouldContain("payment=success");

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var dbReq = await db.CustomOrderRequests.FirstAsync(r => r.Id == detail.Id);
            dbReq.Status.ShouldBe(CustomOrderStatus.Paid);
            var resCount = await db.StockReservations.CountAsync(r => r.OrderId == accepted.OrderId);
            resCount.ShouldBe(0);
        }
    }

    // ─────────────────────────────────────────────────────────────────────────
    // FAZ 6 TESTLERİ: Randevu ve Etkinlik
    // ─────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task ConcurrentBookings_CannotExceedSessionCapacity()
    {
        using var factory = new Phase5And6WebApplicationFactory();
        var (_, _, sessionId) = await SeedWorkshopAsync(
            factory.Services,
            BookingPaymentMode.None,
            0m,
            capacity: 2,
            DateTimeOffset.UtcNow.AddDays(5));

        using var c1 = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });
        using var c2 = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });
        using var c3 = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });

        var t1 = PostCsrfAsync(c1, "/api/v1/bookings", new CreateBookingRequest(sessionId, 1, "Ali", "ali@test.local", "+905321000001", null));
        var t2 = PostCsrfAsync(c2, "/api/v1/bookings", new CreateBookingRequest(sessionId, 1, "Veli", "veli@test.local", "+905321000002", null));
        var t3 = PostCsrfAsync(c3, "/api/v1/bookings", new CreateBookingRequest(sessionId, 1, "Ayşe", "ayse@test.local", "+905321000003", null));

        var responses = await Task.WhenAll(t1, t2, t3);
        responses.Count(r => r.StatusCode == HttpStatusCode.Created).ShouldBe(2);
        responses.Count(r => r.StatusCode == HttpStatusCode.BadRequest).ShouldBe(1);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var session = await db.Sessions.FirstAsync(s => s.Id == sessionId);
        session.BookedCount.ShouldBe(2);
    }

    [Fact]
    public async Task ExpiredPendingPaymentBooking_ReleasesSessionCapacity()
    {
        using var factory = new Phase5And6WebApplicationFactory();
        var (_, _, sessionId) = await SeedWorkshopAsync(
            factory.Services,
            BookingPaymentMode.Full,
            1000m,
            capacity: 2,
            DateTimeOffset.UtcNow.AddDays(5));

        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });

        var r1 = await PostCsrfAsync(client, "/api/v1/bookings",
            new CreateBookingRequest(sessionId, 2, "Mert", "mert@test.local", "+905321112233", null));
        r1.StatusCode.ShouldBe(HttpStatusCode.Created);

        // Kontenjan dolduğu için ikinci talep reddedilir
        var rBlocked = await PostCsrfAsync(client, "/api/v1/bookings",
            new CreateBookingRequest(sessionId, 1, "Ece", "ece@test.local", "+905321112244", null));
        rBlocked.StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        // İlk booking'in hold süresini geçmişe çek + bakım servisini çalıştır
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.Bookings
                .Where(b => b.SessionId == sessionId)
                .ExecuteUpdateAsync(s => s.SetProperty(b => b.ExpiresAt, DateTimeOffset.UtcNow.AddMinutes(-5)));

            var bookingSvc = scope.ServiceProvider.GetRequiredService<IBookingService>();
            var expiredCount = await bookingSvc.ExpirePendingBookingsAsync();
            expiredCount.ShouldBe(1);

            var session = await db.Sessions.FirstAsync(s => s.Id == sessionId);
            session.BookedCount.ShouldBe(0);
        }

        // Artık yeni rezervasyon alınabilir
        var r2 = await PostCsrfAsync(client, "/api/v1/bookings",
            new CreateBookingRequest(sessionId, 2, "Ece", "ece@test.local", "+905321112244", null));
        r2.StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    [Fact]
    public async Task BookingCallback_IsIdempotent_And_PaymentModesWorkCorrectly()
    {
        using var factory = new Phase5And6WebApplicationFactory();

        // 1. Deposit (%30) modu: 1000 x 2 = 2000 toplam, 600 kapora
        var (_, _, depositSessionId) = await SeedWorkshopAsync(
            factory.Services,
            BookingPaymentMode.Deposit,
            1000m,
            capacity: 6,
            DateTimeOffset.UtcNow.AddDays(4),
            depositType: DepositType.Percentage,
            depositAmount: 30m);

        // 2. None + RequiresApproval=true
        var (_, _, approvalSessionId) = await SeedWorkshopAsync(
            factory.Services,
            BookingPaymentMode.None,
            0m,
            capacity: 6,
            DateTimeOffset.UtcNow.AddDays(4),
            requiresApproval: true);

        // 3. None + RequiresApproval=false
        var (_, _, instantSessionId) = await SeedWorkshopAsync(
            factory.Services,
            BookingPaymentMode.None,
            0m,
            capacity: 6,
            DateTimeOffset.UtcNow.AddDays(4),
            requiresApproval: false);

        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true, AllowAutoRedirect = false });

        var depRes = await PostCsrfAsync(client, "/api/v1/bookings",
            new CreateBookingRequest(depositSessionId, 2, "Zeynep", "zeynep@test.local", "+905321112233", null));
        depRes.StatusCode.ShouldBe(HttpStatusCode.Created);
        var depDto = await depRes.Content.ReadFromJsonAsync<BookingDto>(JsonOpts);
        depDto!.Status.ShouldBe(BookingStatus.PendingPayment);
        depDto.PriceSnapshot.ShouldBe(2000m);
        depDto.DepositAmountSnapshot.ShouldBe(600m);
        depDto.PayableOnlineAmount.ShouldBe(600m);

        var initRes = await PostCsrfAsync(client, "/api/v1/payments/iyzico/initialize",
            new InitializeIyzicoRequest(null, "zeynep@test.local", "tr", depDto.ReferenceCode));
        initRes.StatusCode.ShouldBe(HttpStatusCode.OK);
        var initDto = await initRes.Content.ReadFromJsonAsync<InitializeIyzicoResponse>(JsonOpts);

        var payId = "iyzi-bk-" + Guid.NewGuid().ToString("N")[..8];
        factory.FakeGateway.OnRetrieve = (_, convId) => new GatewayRetrieveResult(
            true, "SUCCESS", payId, convId, 600m, "TRY", null, "{}");

        // Çift callback -> tek onay (idempotent)
        var cb1 = await client.PostAsync("/api/v1/payments/iyzico/callback",
            new FormUrlEncodedContent(new Dictionary<string, string> { ["token"] = initDto!.Token }));
        cb1.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        cb1.Headers.Location!.ToString().ShouldContain($"/tr/randevu/{depDto.ReferenceCode}?payment=success");

        var cb2 = await client.PostAsync("/api/v1/payments/iyzico/callback",
            new FormUrlEncodedContent(new Dictionary<string, string> { ["token"] = initDto.Token }));
        cb2.StatusCode.ShouldBe(HttpStatusCode.Redirect);

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var dbBooking = await db.Bookings.FirstAsync(b => b.Id == depDto.Id);
            dbBooking.Status.ShouldBe(BookingStatus.Confirmed);
            dbBooking.DepositPaid.ShouldBeTrue();
            var paidCount = await db.Payments.CountAsync(p => p.BookingId == depDto.Id && p.Status == PaymentStatus.Paid);
            paidCount.ShouldBe(1);
        }

        // Onay gerektiren ücretsiz seans -> PendingApproval
        var appRes = await PostCsrfAsync(client, "/api/v1/bookings",
            new CreateBookingRequest(approvalSessionId, 1, "Can", "can@test.local", "+905321112233", null));
        appRes.StatusCode.ShouldBe(HttpStatusCode.Created);
        var appDto = await appRes.Content.ReadFromJsonAsync<BookingDto>(JsonOpts);
        appDto!.Status.ShouldBe(BookingStatus.PendingApproval);

        // Direkt onaylı ücretsiz seans -> Confirmed
        var instRes = await PostCsrfAsync(client, "/api/v1/bookings",
            new CreateBookingRequest(instantSessionId, 1, "Deniz", "deniz@test.local", "+905321112233", null));
        instRes.StatusCode.ShouldBe(HttpStatusCode.Created);
        var instDto = await instRes.Content.ReadFromJsonAsync<BookingDto>(JsonOpts);
        instDto!.Status.ShouldBe(BookingStatus.Confirmed);
    }

    [Fact]
    public async Task BookingCancellationWindow_RejectsLateCustomerCancel_AdminCancelCreatesRefundRequest_AndFakeRefundWorks()
    {
        using var factory = new Phase5And6WebApplicationFactory();
        // Seans 2 saat sonra başlıyor ama iptal kuralı 24 saat önce!
        var (_, _, soonSessionId) = await SeedWorkshopAsync(
            factory.Services,
            BookingPaymentMode.Full,
            800m,
            capacity: 4,
            DateTimeOffset.UtcNow.AddHours(2),
            cancellationHours: 24);

        using var customerClient = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true, AllowAutoRedirect = false });
        using var adminClient = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });
        await CreateAndLoginUserAsync(factory, adminClient, "Admin");

        var res = await PostCsrfAsync(customerClient, "/api/v1/bookings",
            new CreateBookingRequest(soonSessionId, 1, "Elif", "elif@test.local", "+905321112233", null));
        res.StatusCode.ShouldBe(HttpStatusCode.Created);
        var booking = await res.Content.ReadFromJsonAsync<BookingDto>(JsonOpts);

        // Ödemeyi tamamla
        var initRes = await PostCsrfAsync(customerClient, "/api/v1/payments/iyzico/initialize",
            new InitializeIyzicoRequest(null, "elif@test.local", "tr", booking!.ReferenceCode));
        var initDto = await initRes.Content.ReadFromJsonAsync<InitializeIyzicoResponse>(JsonOpts);
        factory.FakeGateway.OnRetrieve = (_, convId) => new GatewayRetrieveResult(
            true, "SUCCESS", "iyzi-late-" + Guid.NewGuid().ToString("N")[..6], convId, 800m, "TRY", null, "{}");
        await customerClient.PostAsync("/api/v1/payments/iyzico/callback",
            new FormUrlEncodedContent(new Dictionary<string, string> { ["token"] = initDto!.Token }));

        // İptal süresi geçtiği için müşteri iptali reddedilir (400)
        var lateCancelRes = await PostCsrfAsync(customerClient, $"/api/v1/bookings/{booking.ReferenceCode}/cancel",
            new CancelBookingRequest("Gelmeyeceğim", "elif@test.local", "tr"));
        lateCancelRes.StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        // Admin iptal edebilir -> PaymentRefund(Requested) açılır ve kontenjan serbest kalır
        var adminCancelRes = await PostCsrfAsync(adminClient, $"/api/v1/admin/bookings/{booking.Id}/cancel",
            new AdminBookingDecisionRequest("Atölye istisnai iptal"));
        adminCancelRes.StatusCode.ShouldBe(HttpStatusCode.OK);

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var refund = await db.PaymentRefunds.FirstOrDefaultAsync(r => r.Payment.BookingId == booking.Id);
            refund.ShouldNotBeNull();
            refund.Status.ShouldBe(RefundStatus.Requested);
            refund.Amount.ShouldBe(800m);

            var gateway = scope.ServiceProvider.GetRequiredService<IPaymentGateway>();
            var gwRefund = await gateway.RefundAsync(new GatewayRefundRequest(
                Guid.NewGuid().ToString("N"),
                "tx-123",
                800m,
                "TRY",
                "127.0.0.1",
                "İptal iadesi"));
            gwRefund.Succeeded.ShouldBeTrue();
            gwRefund.RefundReference.ShouldNotBeNullOrWhiteSpace();
        }
    }

    [Fact]
    public async Task BookingReminders_SentOnce_And_SessionGenerationRespectsRulesAndOverlap()
    {
        using var factory = new Phase5And6WebApplicationFactory();
        var (locId, srvId, soonSessionId) = await SeedWorkshopAsync(
            factory.Services,
            BookingPaymentMode.None,
            0m,
            capacity: 4,
            DateTimeOffset.UtcNow.AddHours(10),
            requiresApproval: false);

        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });
        using var adminClient = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });
        await CreateAndLoginUserAsync(factory, adminClient, "Admin");

        // Confirmed booking oluştur (10 saat sonra -> 24 saat penceresinde)
        var uniqueEmail = $"bora_{Guid.NewGuid():N}@test.local";
        var bkRes = await PostCsrfAsync(client, "/api/v1/bookings",
            new CreateBookingRequest(soonSessionId, 1, "Bora", uniqueEmail, "+905321112233", null));
        bkRes.StatusCode.ShouldBe(HttpStatusCode.Created);
        var bk = await bkRes.Content.ReadFromJsonAsync<BookingDto>(JsonOpts);

        // .ics endpointi çalışır
        var icsRes = await client.GetAsync($"/api/v1/bookings/{bk!.ReferenceCode}/ics?guestEmail={uniqueEmail}");
        icsRes.StatusCode.ShouldBe(HttpStatusCode.OK);
        var icsText = await icsRes.Content.ReadAsStringAsync();
        icsText.ShouldContain("BEGIN:VCALENDAR");
        icsText.ShouldContain(bk.ReferenceCode);

        // Hatırlatma yalnızca 1 kez gönderilir (background worker veya doğrudan çağrı ile)
        using (var scope = factory.Services.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<IBookingService>();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            await svc.SendUpcomingRemindersAsync();
            var second = await svc.SendUpcomingRemindersAsync();
            second.ShouldBe(0);

            var dbBooking = await db.Bookings.AsNoTracking().FirstAsync(b => b.Id == bk.Id);
            dbBooking.ReminderSentAt.ShouldNotBeNull();

            var reminderEmailCount = await db.EmailOutboxes.CountAsync(e =>
                e.ToAddress == bk.ContactEmail && e.Subject.Contains("Hatırlatma"));
            reminderEmailCount.ShouldBe(1);
        }

        // Aynı mekânda çakışan özel seans ekleme anlaşılır hata ile reddedilir (400)
        var overlapStart = DateTimeOffset.UtcNow.AddHours(10.5);
        var overlapRes = await PostCsrfAsync(adminClient, "/api/v1/admin/sessions",
            new CreateCustomSessionRequest(srvId, locId, overlapStart, overlapStart.AddHours(1), 4));
        overlapRes.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }
}
