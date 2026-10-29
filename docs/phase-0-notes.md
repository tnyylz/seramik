# Faz 0 — İskelet: Tamamlandı

**Tarih:** 2026-10-15 → 2026-10-29  
**Sürüm:** Phase 0 (İskelet)

---

## Ne Yaptık ve Neden

### Backend (.NET 10) — ✅ 0 hata, 0 uyarı

- **`Seramik.slnx`** — .NET 10'un yeni çözüm dosyası formatı (`.slnx`). `.sln` yerine bu kullanılıyor.
- **4 proje** oluşturuldu, bağımlılık zinciri `Api → Infrastructure → Application → Domain` doğru kuruldu.
- **NuGet paketleri:**
  - `Serilog.AspNetCore 10.0.0` — yapısal loglama (MIT)
  - `Swashbuckle.AspNetCore 10.3.0` — Swagger UI, yalnızca Development'ta (Apache 2.0)
  - `FluentValidation 12.2.0` + `FluentValidation.DependencyInjectionExtensions 12.2.0` — (Apache 2.0)
  - `Npgsql.EntityFrameworkCore.PostgreSQL 10.x` — EF Core + PostgreSQL
  - `Microsoft.EntityFrameworkCore.Design 10.x` — migration araçları

- **`Program.cs`** — Tam middleware zinciri:
  - Serilog bootstrap logger → `UseSerilog` (config'den)
  - `ProblemDetails` (RFC 9457) + `GlobalExceptionHandler`
  - `/health` endpoint (JSON detaylı)
  - CORS: `Cors:AllowedOrigins` yapılandırmasından, wildcard yasak
  - Antiforgery: `XSRF-TOKEN` çerez + `X-XSRF-TOKEN` başlık, çift gönderim deseni
  - `AutoValidateAntiforgeryTokenAttribute` — global filtre
  - Swagger: yalnızca Development
  - HTTPS redirect + HSTS: yalnızca **Production**
  - `SecurityHeadersMiddleware`: güvenlik başlıkları
  - `Storage:RootPath` doğrulaması — eksikse uygulama başlamaz

- **Application arayüzleri** — `IEmailSender`, `IImageStorage`, `ICacheService`, `ISmsService`
- **Sabit portlar** — HTTP `5080`, HTTPS `7080`
- **user-secrets** — `Storage:RootPath` ayarlı

### Frontend (Next.js 16.4.1 + Tailwind v4) — ✅ Build başarılı (7/7 sayfa)

- **next-intl 4.x** — `/tr` ve `/en` yönlendirme, `src/proxy.ts` (Next.js 16 convention), `i18n/routing.ts`, `i18n/request.ts`
- **Tailwind v4 renk paleti** — `globals.css @theme` bloğunda:
  - `primary: #1F5F5B` (koyu teal)
  - `secondary: #2F6F8F` (mavi)
  - `sage: #8FB5A3` (yeşil-gri)
  - `surface: #DCEBE6`, `background: #F6F3EC` (krem)
  - `accent: #C8754A` (turuncu)
  - `text: #1C2B2D`
- **Yazı tipleri** — `next/font/google` ile Playfair Display (serif) + Inter (sans-serif); kendi sunucudan
- **`next.config.ts`** — `/api/*` ve `/media/*` → `API_INTERNAL_URL` proxy; withNextIntl wrapper
- **`messages/tr.json`** ve **`messages/en.json`** — 8 namespace, tüm modül anahtarları
- **Route grupları** — `(shop)`, `(account)`, `(content)`, `admin`

---

## Kararlar ve Gerekçeler

| Karar | Gerekçe |
|-------|---------|
| HTTPS redirect yalnızca Production'da | Dev'de Next.js → Backend proxy HTTP kullanıyor; redirect döngü yaratır |
| CSP Report-Only | Önce uyumluluk izlenir, Phase 9'da zorunlu yapılır |
| `AutoValidateAntiforgeryTokenAttribute` global | Tüm state-changing endpoint'ler otomatik korunur |
| `export const instant = false` layout'ta | next-intl v4 + Next.js 16 prerender kuralı uyumluluğu |
| `proxy.ts` (middleware.ts değil) | Next.js 16 yeni file convention |
| `SameSite=Strict` antiforgery çerezi | Auth çerezi Lax, antiforgery Strict — fazladan katman |
| User-secrets ile Storage:RootPath | Disk yolu makineye özel; koda yazılmaz |

---

## Çalıştırma Talimatları

```bash
# Backend (Cwd: C:\Users\tunay\source\repos\seramik\backend)
dotnet run --project src/Seramik.Api

# Frontend dev (Cwd: C:\Users\tunay\source\repos\seramik\frontend)
node "C:\Program Files\nodejs\node_modules\npm\bin\npm-cli.js" run dev

# Sağlık kontrolü
curl http://localhost:5080/health

# Swagger UI (Development)
# http://localhost:5080/swagger

# Vitrin
# http://localhost:3000/tr   →  Türkçe
# http://localhost:3000/en   →  İngilizce
```

---

## Phase 1 Hazırlığı: Veritabanı Kurulumu

Phase 1'e başlamadan önce şu SQL'i `psql -U postgres` ile çalıştırın:

```sql
CREATE USER seramik_app WITH PASSWORD 'GüçlüŞifre123!';
CREATE DATABASE seramik_dev
  OWNER seramik_app
  ENCODING 'UTF8'
  LC_COLLATE 'Turkish_Turkey.1254'
  LC_CTYPE 'Turkish_Turkey.1254'
  TEMPLATE template0;
GRANT ALL PRIVILEGES ON DATABASE seramik_dev TO seramik_app;
\c seramik_dev
CREATE EXTENSION IF NOT EXISTS btree_gist;
```

Sonra connection string'i user-secrets'a ekleyin:
```powershell
dotnet user-secrets set "ConnectionStrings:Default" "Host=localhost;Port=5432;Database=seramik_dev;Username=seramik_app;Password=GüçlüŞifre123!" --project src/Seramik.Api/Seramik.Api.csproj
```
