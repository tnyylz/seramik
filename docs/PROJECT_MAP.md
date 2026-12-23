# Seramik Proje Haritası

## Backend Modülleri
- **Catalog**: `Api/Controllers/V1/{Catalog,AdminCatalog}Controller.cs` | `Application/Modules/Catalog/{CatalogService,ICatalogService,CatalogDtos,CatalogValidators}.cs` | `Domain/Modules/Catalog/CatalogEntities.cs` | `Infrastructure/Persistence/Configurations/CatalogConfigurations.cs`
- **Inventory**: Controller yok | Servis yok (Order/Cart içinde) | `Domain/Modules/Inventory/InventoryEntities.cs` | `Infrastructure/Persistence/Configurations/InventoryConfigurations.cs`
- **Cart**: `Api/Controllers/V1/CartController.cs` | `Application/Modules/Cart/CartModels.cs` & `Infrastructure/Modules/Cart/CartService.cs` | `Domain/Modules/Cart/CartEntities.cs` | `Infrastructure/Persistence/Configurations/CartConfigurations.cs`
- **Orders**: `Api/Controllers/V1/OrdersController.cs` | `Application/Modules/Orders/OrderModels.cs` & `Infrastructure/Modules/Orders/{OrderService,AddressService}.cs` | `Domain/Modules/Orders/OrdersEntities.cs` | `Infrastructure/Persistence/Configurations/OrdersConfigurations.cs`
- **Payments**: `Api/Controllers/V1/PaymentsController.cs` | `Application/Modules/Payments/PaymentModels.cs` & `Infrastructure/Modules/Payments/{PaymentService,IyzicoPaymentGateway}.cs` | `Domain/Modules/Payments/PaymentsEntities.cs` | `Infrastructure/Persistence/Configurations/PaymentsConfigurations.cs`
- **CustomOrders**: `Api/Controllers/V1/{CustomOrders,AdminCustomOrders}Controller.cs` | `Application/Modules/CustomOrders/CustomOrderModels.cs` & `Infrastructure/Modules/CustomOrders/CustomOrderService.cs` | `Domain/Modules/CustomOrders/CustomOrdersEntities.cs` | `Infrastructure/Persistence/Configurations/CustomOrdersConfigurations.cs`
- **Bookings**: `Api/Controllers/V1/{Bookings,AdminBookings}Controller.cs` | `Application/Modules/Bookings/BookingModels.cs` & `Infrastructure/Modules/Bookings/{BookingService,IcsCalendarHelper}.cs` | `Domain/Modules/Bookings/BookingsEntities.cs` | `Infrastructure/Persistence/Configurations/BookingsConfigurations.cs`
- **GiftCards**: Controller yok | Servis yok | `Domain/Modules/GiftCards/GiftCardsEntities.cs` | `Infrastructure/Persistence/Configurations/GiftCardsConfigurations.cs`
- **Reviews**: Controller yok | Servis yok | `Domain/Modules/Reviews/ReviewsEntities.cs` | `Infrastructure/Persistence/Configurations/ReviewsAndFavoritesConfigurations.cs`
- **Favorites**: Controller yok | Servis yok | `Domain/Modules/Favorites/Favorite.cs` | `Infrastructure/Persistence/Configurations/ReviewsAndFavoritesConfigurations.cs`
- **Notifications**: Controller yok | Servis yok | `Domain/Modules/Notifications/NotificationsEntities.cs` | `Infrastructure/Persistence/Configurations/NotificationsConfigurations.cs`
- **Content**: Controller yok | Servis yok | `Domain/Modules/Content/ContentEntities.cs` | `Infrastructure/Persistence/Configurations/ContentConfigurations.cs`
- **Identity**: `Api/Controllers/V1/{Auth,Account}Controller.cs` | `Application/Modules/Identity/{AuthDtos,AuthValidators,IAuthService}.cs` & `Infrastructure/Identity/{ApplicationUser,AuthService,UserAnonymizationService}.cs` | `Domain/Modules/Identity/ConsentRecord.cs` | `Infrastructure/Persistence/Configurations/AuditAndIdentityConfigurations.cs`
- **Audit**: Controller yok | Servis yok | `Domain/Modules/Audit/AuditEntities.cs` | `Infrastructure/Persistence/Configurations/AuditAndIdentityConfigurations.cs`

## Backend Ortak (`backend/src/Seramik.*`)
- **Giriş & DI**: `Seramik.Api/Program.cs`, `Seramik.Application/DependencyInjection.cs`, `Seramik.Infrastructure/DependencyInjection.cs`
- **Veritabanı**: `Seramik.Application/Common/Interfaces/IAppDbContext.cs`, `Seramik.Infrastructure/Persistence/AppDbContext.cs`, `Seed/DataSeeder.cs`
- **Middleware & Filtreler**: `Seramik.Api/Middleware/SecurityHeadersMiddleware.cs`, `Infrastructure/GlobalExceptionHandler.cs`, `Filters/{AdminTwoFactorRequirementFilter,AntiforgeryValidationFilter,FluentValidationFilter}.cs`
- **Background Services**: `Infrastructure/Modules/Bookings/BookingBackgroundServices.cs`, `CustomOrders/CustomOrderQuoteExpirationBackgroundService.cs`, `Inventory/ReservationCleanupBackgroundService.cs`, `Payments/PaymentReconciliationBackgroundService.cs`, `Email/EmailOutboxBackgroundService.cs`
- **Altyapı Servisleri**: `Infrastructure/Storage/{LocalImageStorage,LocalPrivateFileStorage}.cs`, `Email/{FileEmailSender,SmtpEmailSender}.cs`, `Caching/MemoryCacheService.cs`

## Frontend (`frontend/src/` ve `frontend/messages/`)
- **Kök & Admin**: `/` → `app/[locale]/page.tsx`, `app/[locale]/layout.tsx`, `/admin` → `app/[locale]/admin/{page,layout}.tsx`
- **Hesap Rotaları (`app/[locale]/(account)/`)**: `giris`, `kayit`, `eposta-onay`, `sifremi-unuttum`, `sifre-sifirla`, `hesabim`, `hesabim/ozel-siparisler`, `hesabim/randevularim`, `adreslerim`, `favoriler`, `randevularim`, `siparislerim` → `<rota>/page.tsx`
- **Mağaza Rotaları (`app/[locale]/(shop)/`)**: `urunler`, `urunler/[slug]`, `sepet`, `odeme`, `siparis/[orderNumber]`, `ozel-siparis`, `atolye`, `atolye/[slug]`, `randevu`, `randevu/[referans]` → `<rota>/page.tsx`
- **Bileşenler (`components/`)**: `layout/{SiteHeader,SiteFooter,AuthNavStatus,CartNavBadge,LocaleSwitcher}.tsx`, `providers/QueryProvider.tsx`, `shop/{ProductCard,ProductGallery,ProductPurchasePanel}.tsx`, `account/AccountDashboard.tsx`, `bookings/{BookingResultClient,MyBookingsClient,ServiceBookingClient}.tsx`, `custom-orders/{CustomOrderForm,CustomOrdersDashboard}.tsx`
- **İstemci & i18n**: `lib/{auth-api,auth-server,catalog-api,commerce-api,bookings-api,custom-orders-api}.ts`, `i18n/{request,routing}.ts`, `messages/{tr,en}.json`, `proxy.ts`

## Testler (`backend/tests/Seramik.IntegrationTests/`)
- **Altyapı**: `Seramik.IntegrationTests.csproj`, `TestDatabaseFixture.cs`, `AuthWebApplicationFactory.cs`
- **Test Dosyaları**: `AuthIntegrationTests.cs`, `AdditionalConstraintTests.cs`, `BookingConstraintTests.cs`, `UniquenessConstraintTests.cs`, `StockReservationRaceTests.cs`, `ImageStorageTests.cs`, `Phase4CommerceTests.cs`, `Phase5And6Tests.cs`

## Çalıştırma Komutları
- **Backend**: `dotnet run --project backend/src/Seramik.Api`
- **Frontend**: `cd frontend && npm run dev`
- **Migration**: `dotnet ef migrations add <Ad> --project backend/src/Seramik.Infrastructure --startup-project backend/src/Seramik.Api`
- **Test**: `dotnet test backend/Seramik.slnx` (tekil: `dotnet test backend/Seramik.slnx --filter <Ad>`)
