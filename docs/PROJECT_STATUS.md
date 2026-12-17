# Seramik E-Ticaret ve Randevu Platformu — Proje Özeti, Mimari ve Güncel Durum (Handoff)

> Bu dosya, projenin amacını, sabit teknik kararlarını, şu ana kadar tamamlanan fazları, mevcut dosya/test durumunu ve kalan işleri özetler. Yeni bir geliştirici veya yapay zekâ asistanı projeyi bu doküman + `PROJECT_PROMPT.md` + `docs/er-diagram.md` üzerinden doğrudan devralabilir.

---

## 1. Projenin Amacı ve İş Kapsamı

El yapımı seramik ürünleri sergileyen ve satan, görsel ağırlıklı, **TR + EN** çok dilli bir e-ticaret ve atölye randevu platformudur (**Toprak & Sır**).

- **Hedef Pazar ve Ödeme:** İlk sürüm yalnızca Türkiye içi satış yapar; ödeme **TRY** para birimiyle **iyzico Checkout Form** üzerinden alınacaktır (Faz 4'te entegre edilecek).
- **Üç Satış Modeli (Tek Sistemde):**
  1. **Tek seferlik parça (`Unique`):** Stok = 1; sepete eklendiğinde süreli rezervasyon ve çift rezervasyonu engelleyen DB kısıtı.
  2. **Çok adetli ürün (`Multiple`):** Varyasyon bazlı stok yönetimi.
  3. **Kişiye özel sipariş (`CustomOrders`):** Müşteri talep formu + referans görsel, yönetici teklifi, onay ve ödeme.
- **Randevu & Etkinlik (`Bookings`):** Atölye/etkinlik/dükkan ziyareti, çoklu mekân (`Location`), `btree_gist` ile mekân bazlı saat çakışması engelleme, kontenjan kontrolü, tam ödeme / kapora / ödemesiz modları.
- **Ek Modüller:** Hediye çeki (HMAC-SHA256 hash'li, kısmi kullanımlı, ledger'lı), indirim kodları, ön sipariş (`PreOrderEnabled`), doğrulanmış satın alma yorumları, favoriler, gelince haber ver, içerik sayfaları/blog/galeri, özel Admin paneli ve Audit Log.

---

## 2. Sabit Teknoloji Yığını ve Kurallar

- **Proje Kökü:** `C:\Users\tunay\source\repos\seramik`
- **Tek Doğru Kaynak:** `PROJECT_PROMPT.md` (kod yazmadan önce okunmalıdır).
- **Lisans Kuralı:** Tüm bağımlılıklar ücretsiz/açık kaynak olmalıdır. Ticari/ücretli lisanslı kütüphaneler (ImageSharp, AutoMapper, MediatR, MassTransit, Hangfire Pro vb.) **yasaktır**.
- **Backend (`backend/Seramik.slnx`):**
  - ASP.NET Core **.NET 10**, Controller tabanlı, Modüler Monolit + Clean Architecture (`Domain` → `Application` → `Infrastructure` → `Api`).
  - **Veritabanı:** PostgreSQL **18.6** (port 5432), EF Core + Npgsql, `EFCore.NamingConventions` (Apache 2.0) ile `snake_case`.
  - **Kimlik Doğrulama:** ASP.NET Core Identity **Cookie Authentication** (`seramik.auth` HttpOnly, SameSite=Lax, sliding; **JWT KULLANILMAZ**).
  - **Önbellek:** `ICacheService` arkasında `IMemoryCache` (`MemoryCacheService`).
  - **Doğrulama & Hata:** `FluentValidation` (`FluentValidationFilter`) + RFC 9457 `ProblemDetails` (`GlobalExceptionHandler`).
  - **Görsel İşleme:** `SkiaSharp` (MIT) ile 400 / 800 / 1600 px WebP üretimi, EXIF temizleme, magic bytes doğrulama (`LocalImageStorage`).
  - **E-posta:** `EmailOutbox` kuyruğu + `EmailOutboxBackgroundService` + `FileEmailSender` (`.dev-mail/` klasörüne yazar; Production'da MailKit SMTP).
  - **Testler:** xUnit + Shouldly + `Microsoft.AspNetCore.Mvc.Testing` (`Seramik.IntegrationTests`, sadece adı `_test` ile biten DB'ye bağlanır).
- **Frontend (`frontend/`):**
  - **Next.js 16.5.1** (App Router, Turbopack), TypeScript `strict`, **Tailwind CSS v4** (`@theme` ile renkler: krem `#F6F3EC`, petrol yeşili `#1F5F5B`, deniz mavisi `#2F6F8F`, adaçayı `#8FB5A3`, nane `#DCEBE6`, terrakota `#C8754A` yalnızca satın alma butonunda).
  - **Çok Dillilik:** `next-intl` v4 (`/tr` ve `/en`, `messages/tr.json`, `messages/en.json`).
  - **Form & Veri:** React Hook Form + Zod, TanStack Query, `qrcode` (MIT, 2FA QR üretimi için).
  - **Güvenlik:** Next.js `rewrites` ile `/api/:path*` ve `/media/:path*` backend'e (`http://localhost:5080`) proxy'lenir (first-party cookie); mutasyonlarda `XSRF-TOKEN` + `X-XSRF-TOKEN`; CSP `Report-Only`.
- **Veritabanları & Sırlar:**
  - `seramik_dev` (geliştirme) ve `seramik_test` (entegrasyon testleri), kullanıcı `seramik_app`.
  - Şifreler ve `Storage:RootPath`, `Seed:AdminEmail`, `Seed:AdminPassword` **asla** kod/Git içinde tutulmaz; `dotnet user-secrets` kullanılır.

---

## 3. Şu Ana Kadar Yapılanlar (Faz 0 → Faz 3 Tamamlandı)

### Faz 0: İskelet (Tamamlandı)
- 4 katmanlı .NET 10 çözümü (`Seramik.Domain`, `Seramik.Application`, `Seramik.Infrastructure`, `Seramik.Api`), Next.js projesi, `.gitignore`, Serilog, `/health` endpoint'i, `SecurityHeadersMiddleware`, `GlobalExceptionHandler`, Tailwind `@theme` renkleri ve `next-intl` kuruldu.

### Faz 1: Veritabanı Şeması ve Kısıtlar (Tamamlandı)
- 14 modülün tamamını kapsayan **61 tabloluk** şema tasarlandı ve `InitialCreate` + `AddProductImageDimensions` migration'ları `seramik_dev` ile `seramik_test` üzerine uygulandı.
- Kilit kısıtlar:
  - `ix_stock_reservations_exclusive` (tekil ürünlerde çift aktif rezervasyonu önleyen kısmi unique index)
  - `session_no_overlap` (`btree_gist` ile `location_id` bazlı saat çakışması önleme)
  - `ix_bookings_expires_at`, `ix_discount_codes_code_upper` (`upper(code)` unique), `CK_payment_order_xor_booking`, `payment_refunds` tablosu
  - Para/stok/puan/tarih `CHECK` kısıtları ve `xmin` rowversion concurrency token'ları.
- Dokümanlar: `docs/er-diagram.md` (KVKK anonimleştirme matrisi dahil) ve `docs/schema.sql`.

### Faz 2: Katalog, Görsel Hattı ve Vitrin (Tamamlandı)
- **Catalog API (`/api/v1`):**
  - Public (`CatalogController`): `GET /categories`, `GET /collections`, `GET /products` (sayfalama, filtre, sıralama, `locale`, `AsNoTracking`, `ICacheService` önbellekleme), `GET /products/{slug}` (EN boşsa TR fallback).
  - Admin (`AdminCatalogController`, `[Authorize(Roles = "Admin,Staff")]`): Kategori, ürün, varyasyon CRUD, görsel yükleme/silme, stok girişi (`AdjustStock`).
- **Görsel Yükleme Hattı (`LocalImageStorage` + `/media`):**
  - Magic bytes (JPEG/PNG/WebP), 10 MB / 8000 px / 40 MP sınırı, EXIF oryantasyon + temizleme, SkiaSharp ile `400/800/1600` WebP üretimi, orijinaller servis edilmez, `/media` statik sunumu (uzun `Cache-Control`, path traversal korumalı, dizin listeleme kapalı).
- **Frontend Vitrin:**
  - `SiteHeader`, `SiteFooter`, `ProductCard`, `ProductGallery` (zoom), `ProductPurchasePanel` (varyasyon seçimi; sepet/ödeme butonları şimdilik devre dışı).
  - Sayfalar: Ana sayfa (`/[locale]`), Ürün listesi/kategori (`/[locale]/urunler`), Ürün detay (`/[locale]/urunler/[slug]`) — `next/image`, blur placeholder, `hreflang` meta.

### Faz 3: Üyelik, Güvenlik, 2FA ve KVKK Anonimleştirme (Tamamlandı — Güncel Aşama)
- **Güvenlik Güncellemesi:** Next.js `16.5.1` sürümüne yükseltildi; `npm audit --audit-level=high` **0 yüksek/kritik açık** veriyor.
- **Backend Auth (`/api/v1/auth`, `AuthController`, `AuthService`):**
  - `csrf`, `me`, `register`, `confirm-email`, `resend-confirmation`, `login`, `logout`, `forgot-password`, `reset-password`, `change-password`, `2fa/setup`, `2fa/enable`, `2fa/disable`, `2fa/recovery-codes`, `delete-account`, `POST /api/v1/admin/users/{userId}/anonymize`.
  - Güçlü parola politikası, 5 hatalı denemede 15 dk kilitlenme, zorunlu e-posta onayı, account enumeration koruması, giriş/çıkış/hatalı giriş `AuditLog` kayıtları.
  - **Admin 2FA Zorunluluğu (`AdminTwoFactorRequirementFilter`):** `Admin`/`Staff` 2FA kurmadan `/api/v1/auth/*` dışındaki admin uçlarına erişemez (`403`, `2fa_setup_required`). Development'ta `Auth:RequireAdminTwoFactor=false` ile test için kapatılabilir; Production'da daima zorunlu.
  - **Rate Limiting:** `"auth"` politikası (`login`, `register`, `forgot-password`, `resend-confirmation` için IP bazlı `429 TooManyRequests`).
  - **Antiforgery:** `AntiforgeryValidationFilter` ile `XSRF-TOKEN` + `X-XSRF-TOKEN` çift gönderim doğrulaması.
  - **KVKK (`UserAnonymizationService`):** Kullanıcı silme/anonimleştirme (`users` anonimleştirilir; `user_claims/logins/tokens`, `addresses`, `back_in_stock_subscriptions` silinir; `email_outboxes`, `reviews.display_name`, `bookings`, `audit_logs` maskelenir; `orders` ve `consent_records` yasal saklama nedeniyle korunur).
  - **IDOR Korumalı Hesap İskeleti (`AccountController`):** `/api/v1/account/orders`, `/orders/{id}`, `/bookings`, `/favorites`.
- **Frontend Auth & Hesap:**
  - Sayfalar: `/giris`, `/kayit`, `/eposta-onay`, `/sifremi-unuttum`, `/sifre-sifirla`, `/hesabim` (`AccountDashboard`: şifre değiştir, TOTP QR + kurtarma kodları, KVKK hesap silme), `/siparislerim`, `/randevularim`, `/favoriler` (boş durum iskeletleri), `/admin` (giriş yoksa `/giris`'e yönlendirme, yetkisizde 403, `noindex`).
  - Header'da TanStack Query `/me` ile dinamik giriş/hesabım/çıkış menüsü (`AuthNavStatus`), Server Component'lerde `getServerSession()` ile `Cookie` başlığı iletimi.

---

## 4. Doğrulama ve Test Durumu

- **Backend Testleri:** `dotnet test backend/Seramik.slnx` → **25/25 başarılı** (0 hata, 0 atlanan):
  - DB şema & kısıt testleri (`StockReservationRaceTests`, `BookingConstraintTests`, `UniquenessConstraintTests`, `AdditionalConstraintTests`)
  - Görsel güvenlik testi (`ImageStorageTests`: sahte `.jpg` içi `.exe` reddi + WebP varyant üretimi)
  - Auth & Güvenlik testleri (`AuthIntegrationTests`: kayıt→onay→giriş→me, 5 yanlışta kilitlenme, onaysız e-posta reddi, Admin 2FA zorunluluğu, IDOR koruması, `AnonymizeUser`, Rate Limit 429)
- **Frontend Build:** `cd frontend && npm.cmd run build` → **Başarılı** (TypeScript strict hatasız, tüm `/tr` ve `/en` rotaları derleniyor).
- **Bilinen Küçük Uyarılar (Bloklayıcı Değil):**
  - `LocalImageStorage.cs` içinde `SKCanvas.DrawBitmap` için `CS0618` obsolete uyarısı (SkiaSharp 4.x `SKSamplingOptions` overload uyarısı).
  - `Microsoft.AspNetCore.Identity.EntityFrameworkCore` 10.0.14 için NuGet `NU1902`/`NU1903` uyarısı (paket güncellemesi sonraki bakım turunda yapılabilir).
  - `frontend` tarafında `semver` için 1 moderate npm audit uyarısı (high/critical **0**).

---

## 5. Sıradaki Fazlar ve Eksik Kalanlar

Şu anda **Faz 3 tamamlanmış**, **Faz 4'e geçilmeye hazır** durumdadır:

- **Faz 4 (Sıradaki):** Sepet (misafir + üye, girişte birleştirme), stok rezervasyonu (tek seferlik + varyasyonlu, transaction içinde süresi dolmuş `Active` rezervasyonların `Expired` yapılması + arka plan süre dolumu servisi), **iyzico Checkout Form (sandbox)**, `[IgnoreAntiforgeryToken]` ile idempotent callback + sunucu-sunucu doğrulama, sipariş durum akışı, sipariş e-postaları, mesafeli satış/ön bilgilendirme onay kutuları.
- **Faz 5:** Kişiye özel sipariş talep/teklif/onay/ödeme akışı.
- **Faz 6:** Randevu ve atölye modülü (takvim, kontenjan atomik `UPDATE`, kapora/tam/onaylı modlar, hatırlatma job'ı, süresi dolan hold'ların serbest bırakılması).
- **Faz 7:** Tam Admin paneli (ürün/varyasyon/stok/görsel CRUD UI, sipariş & kargo takip, özel sipariş teklif, randevu yönetimi, yorum onay, kullanıcı/rol, audit log görüntüleme).
- **Faz 8:** Hediye çeki satışı/kullanımı/kısmi bakiye, indirim kodu, ön sipariş arayüzü, yorumlar, favoriler, gelince haber ver, blog/galeri/hakkımızda sayfaları.
- **Faz 9:** Güvenlik sertleştirme (CSP enforcement), performans/Lighthouse, SEO (sitemap, JSON-LD), KVKK/yasal metin sayfaları, yedekleme ve VPS dağıtım dokümanı.

---

## 6. Lokal Çalıştırma ve Dev Admin Girişi

- **Backend:** `dotnet run --project backend/src/Seramik.Api --launch-profile http` → `http://localhost:5080` (Swagger: `/swagger`, Health: `/health`)
- **Frontend:** `cd frontend && npm.cmd run dev` → `http://localhost:3000` (`/tr`, `/en`)
- **Testler:** `dotnet test backend/Seramik.slnx`
- **Dev Admin Girişi:** `dotnet user-secrets` içine `Seed:AdminEmail` ve `Seed:AdminPassword` tanımlanırsa uygulama açılışında `DataSeeder` admini oluşturur. Admin giriş yaptıktan sonra `/tr/hesabim` üzerinden TOTP 2FA kurulumunu tamamlayarak `/tr/admin` paneline erişebilir (veya geliştirme testlerinde `Auth:RequireAdminTwoFactor=false` kullanılabilir).
