# Toprak & Sır — Handmade Ceramics E-Commerce & Studio Platform

**Toprak & Sır** is a full-stack e-commerce, bespoke commission, and pottery workshop booking platform designed for an artisan ceramics studio. It brings together ready-to-ship and one-of-a-kind stoneware sales, custom order quoting workflows, scheduled workshop sessions, digital gift cards, and a role-based admin dashboard in a single cohesive application.

![Toprak & Sır Studio](frontend/public/images/hero-ceramic.jpg)

---

## Key Features

### Storefront & E-Commerce
- **Unique & Multiple-Quantity Products**: Database-level exclusive reservation constraints for one-of-a-kind (*Unique*) pieces to prevent concurrent cart locking, plus SKU/option variants, stock tracking, and pre-order support for multi-unit items.
- **Search, Filtering & Recommendations**: Full-text name/description search, min/max price filtering, in-stock-only toggle, category and sort controls, plus **"Similar Products"** and **"Customers Also Bought"** recommendations on product detail pages.
- **Cart & Server-Side Pricing**: Seamless guest (`guest_token` cookie) and authenticated cart management, timed stock reservations, free-shipping threshold progress, discount coupons, and gift card redemption—all calculated strictly on the server in `TRY`.
- **iyzico Payment Integration**: Hosted Checkout Form integration without storing card data, featuring idempotent callback verification and atomic order/stock updates.

### Workshops, Custom Orders & Engagement
- **Workshop & Session Booking**: Locations, services (`Full` / `Deposit` / `None` payment modes), weekly availability rules, holiday exceptions, automatic session generation, `.ics` calendar exports, and email confirmations.
- **Custom Order Quoting Workflow**: Authenticated customers submit bespoke design requests with reference images; staff/admin issue time-limited quotes tracked through a strict state machine (`PendingQuote → Quoted → Accepted → Paid → InProduction → Completed`).
- **Digital Gift Cards**: HMAC-SHA256 hashed gift card codes, automatic activation and email delivery upon payment confirmation, and rate-limited balance lookup.
- **Customer Experience**: Favorites, back-in-stock email subscriptions, moderated product reviews, and full bilingual support (`tr` / `en`).

### Admin Panel (`/admin`)
- Role-based access (`Admin` & `Staff`, with refunds, user/role management, and site settings restricted to `Admin`), mandatory 2FA in production, and masked `AuditLog` tracking on every write operation.
- Dashboard KPIs, product/variant/WebP image management, stock movements, order & shipment tracking, workshop session calendar, review moderation queue, XSS-sanitized Markdown CMS (About, Blog, Gallery, FAQ, Legal pages), and formula-injection-safe CSV reports.

---

## Tech Stack

### Backend
- **Framework**: .NET 10 / ASP.NET Core 10 (Modular Clean Architecture: `Api`, `Application`, `Domain`, `Infrastructure`)
- **Database & ORM**: PostgreSQL + Entity Framework Core 10 (`Npgsql`, `EFCore.NamingConventions`, `xmin` optimistic concurrency)
- **Auth & Security**: ASP.NET Core Identity (HttpOnly Cookie Auth + TOTP / Email 2FA), Double-Submit Antiforgery (`XSRF-TOKEN`), Rate Limiting (`auth`, `commerce`, `reviews`)
- **Validation & Processing**: FluentValidation, SkiaSharp (EXIF stripping and `400/800/1600 px` WebP generation), Iyzipay SDK, MailKit, Serilog

### Frontend
- **Framework**: Next.js 16.5 (App Router, Turbopack) & React 19
- **Language & Styling**: TypeScript 5, Tailwind CSS v4
- **i18n & State**: `next-intl` (`tr` / `en`), TanStack Query v5, React Hook Form + Zod
- **Utilities**: `qrcode` (2FA QR setup), `framer-motion`

---

## Project Structure

```text
seramik/
├── backend/
│   ├── src/
│   │   ├── Seramik.Api/            # Controllers, Middleware, Filters, Program.cs
│   │   ├── Seramik.Application/    # Service interfaces, DTOs, FluentValidation, Security helpers
│   │   ├── Seramik.Domain/         # Domain entities (Catalog, Orders, Bookings, GiftCards, etc.)
│   │   └── Seramik.Infrastructure/ # EF Core AppDbContext, Migrations, Services, Seed, Storage
│   └── tests/
│       └── Seramik.IntegrationTests/ # Real PostgreSQL tests for race conditions, payments, auth & admin
├── frontend/
│   ├── messages/                   # tr.json & en.json translation files
│   ├── public/images/              # Studio & storefront imagery
│   └── src/
│       ├── app/[locale]/           # Storefront, account & admin routes
│       ├── components/             # Modular UI components
│       └── lib/                    # API clients & helpers
└── docs/
    ├── PROJECT_MAP.md              # Module & file map
    ├── SITE_ISLEYIS_VE_OZELLIKLER.md # Detailed page-by-page functional guide
    └── DEPLOYMENT.md               # Production deployment & environment notes
```

---

## Getting Started

### Prerequisites
- [.NET 10 SDK](https://dotnet.microsoft.com/)
- [Node.js 20+](https://nodejs.org/)
- [PostgreSQL](https://www.postgresql.org/) (`seramik_dev` and `seramik_test` databases)

### 1. Backend Setup & Run
```powershell
# Configure required user secrets
dotnet user-secrets set "ConnectionStrings:Default" "Host=localhost;Port=5432;Database=seramik_dev;Username=postgres;Password=YOUR_PASSWORD" --project backend/src/Seramik.Api
dotnet user-secrets set "Storage:RootPath" "C:\path\to\seramik\uploads" --project backend/src/Seramik.Api

# (Optional) Initial admin seed credentials
dotnet user-secrets set "Seed:AdminEmail" "admin@topraksir.local" --project backend/src/Seramik.Api
dotnet user-secrets set "Seed:AdminPassword" "StrongPassword123!" --project backend/src/Seramik.Api

# Apply database migrations
dotnet ef database update --project backend/src/Seramik.Infrastructure --startup-project backend/src/Seramik.Api

# Start the API server (http://localhost:5080)
dotnet run --project backend/src/Seramik.Api
```

### 2. Frontend Setup & Run
```powershell
cd frontend
npm install
npm run dev
```
The frontend runs at `http://localhost:3000`, proxying `/api/**` and `/media/**` to the backend via Next.js `rewrites`.

### 3. Tests & Type Checking
```powershell
# Backend integration tests
dotnet test backend/Seramik.slnx

# Frontend type check & production build
cd frontend
npx tsc --noEmit
npm run build
```

---

## Documentation
- Page-by-page functional & business rules guide: [docs/SITE_ISLEYIS_VE_OZELLIKLER.md](docs/SITE_ISLEYIS_VE_OZELLIKLER.md)
- Codebase module map: [docs/PROJECT_MAP.md](docs/PROJECT_MAP.md)
- Production deployment notes: [docs/DEPLOYMENT.md](docs/DEPLOYMENT.md)
