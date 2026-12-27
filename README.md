# Toprak & Sır — El Yapımı Seramik E-Ticaret ve Atölye Platformu

**Toprak & Sır**, el yapımı seramik ürünlerin satışını, kişiye özel tasarım siparişlerinin teklif–onay–ödeme sürecini, fiziksel atölye seans rezervasyonlarını ve dijital hediye çeklerini tek bir modern web platformunda birleştiren tam kapsamlı (full-stack) bir e-ticaret ve stüdyo yönetim uygulamasıdır.

![Toprak & Sır Stüdyo](frontend/public/images/hero-ceramic.jpg)

---

## Öne Çıkan Özellikler

### Mağaza & E-Ticaret
- **Tekil (*Unique*) ve Çok Adetli (*Multiple*) Ürünler**: Tekil ürünlerde eşzamanlı sepet kilitlemeyi önleyen veritabanı düzeyinde rezervasyon kontrolü; çok adetli ürünlerde varyasyon (SKU/seçenek) bazlı stok ve ön sipariş desteği.
- **Arama, Filtreleme ve Öneriler**: Ad/açıklama arama, min/max fiyat aralığı, "yalnızca stoktakiler" filtresi, kategori/sıralama; ürün detayında **"Benzer Ürünler"** ve **"Bunu Alanlar Şunları da Sepetine Ekledi"** önerileri.
- **Sepet & Sunucu Tarafı Fiyatlama**: Misafir (`guest_token`) ve üyelikli sepet yönetimi, stok rezervasyon sayacı, ücretsiz kargo eşiği, indirim kuponu ve hediye çeki doğrulama.
- **iyzico Ödeme Entegrasyonu**: Kart verisi tutulmadan Checkout Form entegrasyonu, idempotent callback doğrulama ve atomik sipariş/stok güncellemesi.

### Atölye, Özel Sipariş ve Etkileşim
- **Atölye & Seans Rezervasyonu**: Mekânlar, hizmetler (`Full` / `Deposit` / `None` ödeme modları), haftalık müsaitlik kuralları ve tatil istisnaları üzerinden otomatik seans üretimi, `.ics` takvim çıktısı ve e-posta bildirimleri.
- **Kişiye Özel Sipariş Akışı**: Müşterilerin referans görsellerle talep oluşturması, adminin fiyat/süre/geçerlilik içeren teklif sunması ve durum makinesi (`PendingQuote → Quoted → Accepted → Paid → InProduction → Completed`) ile takip.
- **Dijital Hediye Çeki**: HMAC-SHA256 özetli hediye çeki üretimi, ödeme onayı sonrası otomatik aktivasyon ve bakiye sorgulama.
- **Müşteri Deneyimi**: Favoriler, stoğa gelince haber ver aboneliği, onaylı ürün yorumları ve Türkçe/İngilizce (`tr` / `en`) tam çoklu dil desteği.

### Yönetim Paneli (`/admin`)
- `Admin` ve `Staff` rol ayrımı (para iadeleri, kullanıcı/rol yönetimi ve site ayarları yalnızca `Admin`), canlı ortamda zorunlu 2FA ve tüm yazma işlemlerinde maskelenmiş `AuditLog` kaydı.
- Panel özeti, ürün/varyasyon/WebP görsel yönetimi, stok hareketleri, sipariş ve kargo yönetimi, atölye seans takvimi, yorum onay kuyruğu, güvenli Markdown CMS (Hakkımızda, Blog, Galeri, SSS, KVKK, Mesafeli Satış) ve CSV enjeksiyon korumalı raporlar.

---

## Kullanılan Teknolojiler

### Backend
- **Framework**: .NET 10 / ASP.NET Core 10 (Modular Clean Architecture: `Api`, `Application`, `Domain`, `Infrastructure`)
- **Veritabanı & ORM**: PostgreSQL + Entity Framework Core 10 (`Npgsql`, `EFCore.NamingConventions`, `xmin` iyimser eşzamanlılık)
- **Kimlik & Güvenlik**: ASP.NET Core Identity (HttpOnly Cookie Auth + TOTP / E-posta 2FA), Çift Gönderimli Antiforgery (`XSRF-TOKEN`), Rate Limiting (`auth`, `commerce`, `reviews`)
- **Doğrulama & İşleme**: FluentValidation, SkiaSharp (EXIF temizleme ve 400/800/1600 WebP üretimi), Iyzipay SDK, MailKit, Serilog

### Frontend
- **Framework**: Next.js 16.5 (App Router, Turbopack) & React 19
- **Dil & Stil**: TypeScript 5, Tailwind CSS v4
- **Çoklu Dil & State**: `next-intl` (`tr` / `en`), TanStack Query v5, React Hook Form + Zod
- **Diğer**: `qrcode` (2FA QR üretimi), `framer-motion`

---

## Proje Yapısı

```text
seramik/
├── backend/
│   ├── src/
│   │   ├── Seramik.Api/            # Controller'lar, Middleware, Program.cs, Filtreler
│   │   ├── Seramik.Application/    # Servis arayüzleri, DTO'lar, FluentValidation, Güvenlik
│   │   ├── Seramik.Domain/         # Modül varlıkları (Catalog, Orders, Bookings, GiftCards, vb.)
│   │   └── Seramik.Infrastructure/ # EF Core AppDbContext, Migration'lar, Servisler, Seed, Storage
│   └── tests/
│       └── Seramik.IntegrationTests/ # Gerçek PostgreSQL üzerinde stok yarışı, ödeme, auth ve admin testleri
├── frontend/
│   ├── messages/                   # tr.json & en.json çeviri dosyaları
│   ├── public/images/              # Stüdyo ve vitrin görselleri
│   └── src/
│       ├── app/[locale]/           # Vitrin, hesap ve yönetim paneli sayfaları
│       ├── components/             # Modüler UI bileşenleri
│       └── lib/                    # API istemcileri ve yardımcılar
└── docs/
    ├── PROJECT_MAP.md              # Dosya ve modül haritası
    ├── SITE_ISLEYIS_VE_OZELLIKLER.md # Tüm alt sayfaların ayrıntılı işleyiş rehberi
    └── DEPLOYMENT.md               # Yayın ve ortam yapılandırma notları
```

---

## Kurulum ve Yerel Çalıştırma

### Gereksinimler
- [.NET 10 SDK](https://dotnet.microsoft.com/)
- [Node.js 20+](https://nodejs.org/)
- [PostgreSQL](https://www.postgresql.org/) (`seramik_dev` ve testler için `seramik_test` veritabanları)

### 1. Backend Yapılandırması ve Çalıştırma
```powershell
# Gizli anahtarları user-secrets ile tanımlayın
dotnet user-secrets set "ConnectionStrings:Default" "Host=localhost;Port=5432;Database=seramik_dev;Username=postgres;Password=SIFRENIZ" --project backend/src/Seramik.Api
dotnet user-secrets set "Storage:RootPath" "C:\yol\seramik\uploads" --project backend/src/Seramik.Api

# (Opsiyonel) İlk admin kullanıcısı ve iyzico sandbox anahtarları
dotnet user-secrets set "Seed:AdminEmail" "admin@topraksir.local" --project backend/src/Seramik.Api
dotnet user-secrets set "Seed:AdminPassword" "GucluSifre123!" --project backend/src/Seramik.Api

# Veritabanı şemasını uygulayın
dotnet ef database update --project backend/src/Seramik.Infrastructure --startup-project backend/src/Seramik.Api

# API sunucusunu başlatın (http://localhost:5080)
dotnet run --project backend/src/Seramik.Api
```

### 2. Frontend Kurulumu ve Çalıştırma
```powershell
cd frontend
npm install
npm run dev
```
Uygulama varsayılan olarak `http://localhost:3000` adresinde açılır; `/api/**` ve `/media/**` istekleri Next.js `rewrites` üzerinden backend'e yönlendirilir.

### 3. Testler ve Tip Kontrolü
```powershell
# Backend entegrasyon testleri
dotnet test backend/Seramik.slnx

# Frontend tip kontrolü ve production build
cd frontend
npx tsc --noEmit
npm run build
```

---

## Dokümantasyon
- Tüm alt sayfaların ve iş kurallarının ayrıntılı özeti için: [docs/SITE_ISLEYIS_VE_OZELLIKLER.md](docs/SITE_ISLEYIS_VE_OZELLIKLER.md)
- Modül ve dosya haritası için: [docs/PROJECT_MAP.md](docs/PROJECT_MAP.md)
- Production yayın adımları için: [docs/DEPLOYMENT.md](docs/DEPLOYMENT.md)
