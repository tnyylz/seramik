# Faz 1 — Veritabanı Şeması ve Altyapı: Tamamlandı

**Tarih:** 2026-10-29  
**Sürüm:** Phase 1 (Tüm Modüllerin Şeması, EF Core, İlk Migration, Seed, Entegrasyon Testleri)

---

## 1. Uygulanan Kapsam Özeti

`PROJECT_PROMPT.md` Bölüm 11'e ve onaylanan `docs/er-diagram.md` tasarımına uygun olarak **14 modülün tamamı** için domain entity'leri, EF Core yapılandırmaları, ilk migration, seed mantığı ve PostgreSQL veritabanı entegrasyon testleri başarıyla tamamlandı.

### A. Modüller ve Tablolar (60 Tablo)

1. **Identity**: `AspNetUsers` (`ApplicationUser` ile genişletilmiş), `AspNetRoles` (`ApplicationRole`), `AspNetUserRoles`, `ConsentRecord` (KVKK, Cookie, Marketing). Domain katmanı `UserId (Guid)` tutar, Identity paketine bağımsızdır.
2. **Catalog**: `Category`, `CategoryTranslation`, `Product`, `ProductTranslation`, `ProductVariant`, `ProductImage`, `Tag`, `ProductTag`, `Collection`, `CollectionTranslation`, `CollectionProduct`. Tek seferlik (`Unique`) / çok adetli (`Multiple`) ayrımı, `(locale, slug)` tekillik kısıtları.
3. **Inventory**: `StockItem` (QuantityOnHand, QuantityReserved), `StockReservation`, `StockMovement` (ledger).
4. **Cart**: `Cart` (misafir + üye), `CartItem` (fiyat snapshot'ı).
5. **Orders**: `Address` (soft-delete), `Order` (kapsamlı teslimat adresi snapshot'ı, xmin concurrency), `OrderItem` (ad/fiyat snapshot'ı), `OrderStatusHistory`, `Shipment`.
6. **Payments**: `Payment` (iyzico token, paymentId, conversationId; conversationId ve paymentId UNIQUE idempotency garantisi), `PaymentEvent` (ham payload logu). **Kart verisi asla tutulmaz**.
7. **CustomOrders**: `CustomOrderRequest`, `CustomOrderQuote`, `CustomOrderAttachment`, `CustomOrderStatusHistory`.
8. **Bookings**: `Location`, `Service`, `ServiceTranslation` (`PaymentMode`: Full/Deposit/None), `AvailabilityRule`, `AvailabilityException`, `Session`, `Booking`.
9. **GiftCards**: `GiftCard` (HMAC hash + son 4 hane, xmin concurrency), `GiftCardTransaction` (ledger), `DiscountCode`, `DiscountRedemption`.
10. **Reviews**: `Review` (`(user_id, product_id)` UNIQUE, doğrulanmış satın alma alanı), `ReviewImage`.
11. **Favorites**: `Favorite` (`(user_id, product_id)` UNIQUE).
12. **Notifications**: `BackInStockSubscription`, `EmailOutbox` (kuyruk durumu, deneme sayısı, hata).
13. **Content**: `Page`, `PageTranslation`, `BlogPost`, `BlogPostTranslation`, `GalleryItem`, `GalleryItemTranslation`.
14. **Audit**: `AuditLog` (JSONB old/new values, IP, actor), `SiteSetting` (anahtar/değer).

---

## 2. Kilit Teknik Kararlar ve Güvenceler

- **Generic Repository YOK**: `IAppDbContext` (Application katmanı) açıkça tüm `DbSet<T>`'leri tanımlar. Servisler bu arayüz üzerinden çalışır.
- **snake_case Şema**: `EFCore.NamingConventions` (Apache 2.0) ile tüm tablo ve kolonlar küçük harf alt tireli olarak oluşturuldu.
- **Para & Zaman Tipleri**: Para alanları `numeric(12,2)` + `currency` (TRY); zaman alanları `timestamptz` (UTC).
- **Cascade Delete Engeli**: CartItem hariç tüm yabancı anahtarlarda `DeleteBehavior.Restrict` uygulandı.
- **Soft Delete**: `ISoftDelete` uygulayan tablolarda global query filter (`!IsDeleted`) aktif.
- **Optimistic Concurrency**: `StockItem`, `Order`, `Payment`, `Session`, `GiftCard` tablolarında `uint Version` alanı PostgreSQL `xmin` sistem kolonuna bağlanarak eşzamanlı çakışmalar donanımsal olarak engellendi.
- **Randevu Çakışma Önleme**: `btree_gist` uzantısı ile `session_no_overlap` exclusion constraint (`service_id WITH =, tstzrange(starts_at, ends_at, '[)') WITH &&`) uygulandı.
- **Kontenjan ve Stok Kısıtları**:
  - `CK_session_booked_count_within_capacity` (`booked_count <= capacity`)
  - `CK_session_booked_count_non_negative` (`booked_count >= 0`)
  - `CK_stock_item_available_stock_non_negative` (`quantity_on_hand - quantity_reserved >= 0`)
- **ICacheService**: `MemoryCacheService` (`IMemoryCache` tabanlı) hazırlandı ve DI'a eklendi.

---

## 3. Seed Mekanizması

[`DataSeeder.cs`](file:///C:/Users/tunay/source/repos/seramik/backend/src/Seramik.Infrastructure/Persistence/Seed/DataSeeder.cs):
- Roller: `Admin`, `Staff`, `Customer`
- Admin kullanıcısı: **Şifre asla koda yazılmaz**. Yalnızca Development ortamında `user-secrets` (`Seed:AdminEmail`, `Seed:AdminPassword`) tanımlıysa oluşturulur, yoksa güvenle atlanır.
- Örnek çift dilli (TR/EN) kategoriler ("Vazolar", "Tabak & Kupa") ve ürünler ("Kobalt Mavi Seramik Vazo" - Unique tekil parça, "Toprak Dokulu Seramik Kupa" - Multiple stoklu).
- Örnek mekân ve çark atölyesi hizmeti.

---

## 4. Entegrasyon Testleri

[`Seramik.IntegrationTests`](file:///C:/Users/tunay/source/repos/seramik/backend/tests/Seramik.IntegrationTests) projesi doğrudan yerel `seramik_test` PostgreSQL veritabanına bağlanarak çalışır.

Test Sonuçları:
```text
Başarılı!  - Başarısız: 0, Başarılı: 7, Atlanan: 0, Toplam: 7, Süre: 1 s
```

1. **`StockItem_ConcurrentUpdates_ThrowsDbUpdateConcurrencyException`**: İki eşzamanlı istemci aynı tekil ürünü rezerve etmeye çalıştığında `xmin` sayesinde ikinci işlemin `DbUpdateConcurrencyException` fırlattığı doğrulandı.
2. **`StockItem_ExceedingAvailableStock_ViolatesCheckConstraint`**: Mevcut stoktan fazla rezervasyonda DB CHECK kısıtının çalıştığı doğrulandı.
3. **`Session_OverlappingTimeslots_ViolatesExclusionConstraint`**: Aynı hizmet için çakışan saatlerde oturum açılmasında `btree_gist` `session_no_overlap` exclusion kısıtının çalıştığı doğrulandı.
4. **`Session_BookedCountExceedingCapacity_ViolatesCheckConstraint`**: Kapasiteyi aşan rezervasyon denemesinde DB CHECK kısıtının çalıştığı doğrulandı.
5. **`Review_DuplicateUserAndProduct_ViolatesUniqueConstraint`**: Aynı kullanıcının aynı ürüne mükerrer yorum yapamayacağı doğrulandı.
6. **`Favorite_DuplicateUserAndProduct_ViolatesUniqueConstraint`**: Aynı kullanıcının aynı ürünü mükerrer favorileyemeyeceği doğrulandı.
7. **`ProductTranslation_DuplicateLocaleAndSlug_ViolatesUniqueConstraint`**: Aynı dilde aynı slug'a sahip ürün eklenemeyeceği doğrulandı.

---

## 5. Doğrulama Komutları

```powershell
# Backend Derleme (0 Hata, 0 Uyarı)
dotnet build backend/Seramik.slnx

# Entegrasyon Testleri (7/7 Başarılı)
dotnet test backend/tests/Seramik.IntegrationTests/Seramik.IntegrationTests.csproj

# Frontend Derleme (7/7 Sayfa Başarılı)
cd frontend
node "C:\Program Files\nodejs\node_modules\npm\bin\npm-cli.js" run build
```
