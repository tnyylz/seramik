# Faz 1 — Veritabanı Şema Tasarımı

> [!IMPORTANT]
> Bu belge Aşama A çıktısıdır. Onaylandıktan sonra Aşama B'de entity, EF Core yapılandırması, migration, seed ve testler yazılacaktır.

---

## Genel Tasarım Kararları

| Karar | Uygulama |
|---|---|
| **Birincil anahtar** | `uuid` — C#'ta `Guid.CreateVersion7()` (zaman sıralı, index dostu) |
| **Para** | `numeric(12,2)` + `currency varchar(3)` (şimdilik sabit `"TRY"`, ileride çok para birimine hazır) |
| **Zaman** | `timestamptz` (UTC). Gösterimde `Europe/Istanbul`'a çevrilen yalnızca sunucu/frontend sorumluluğu |
| **Enum'lar** | `varchar` olarak saklanır (okunabilir, migration gerektirmiyor), EF Core'da C# `enum`'a map edilir |
| **Tablo/kolon isimleri** | `snake_case` — `EFCore.NamingConventions` (Apache 2.0) paketi ile otomatik |
| **Soft delete** | Kullanıcıya görünen varlıklarda `is_deleted` + EF Core global query filter. Sipariş/ödeme/audit tablolarında soft delete **yok** |
| **Cascade delete** | **YOK** — tüm FK'ler `Restrict`. Silme işlemleri uygulama katmanında yönetilir |
| **Optimistic concurrency** | `xmin` system column (PostgreSQL'e özgü) — stok, hediye çeki bakiyesi, rezervasyon, sipariş tablolarında |
| **Soft-delete entity'leri** | `ApplicationUser`, `Category`, `Product`, `Collection`, `Service`, `Review`, `Page`, `BlogPost`, `GalleryItem` |
| **Konfigürasyon** | Her modül için `IEntityTypeConfiguration<T>` — `Infrastructure/Modules/<ModuleName>/` klasöründe |
| **Repository** | **Generic repository YOK.** `IAppDbContext` (Application katmanı) arayüzü ile gerekli `DbSet<T>`'ler açıkça tanımlanır |

---

## Paket Lisans Notu

| Paket | Lisans | Onay |
|---|---|---|
| `EFCore.NamingConventions` | Apache 2.0 | ✅ |
| `Microsoft.AspNetCore.Identity.EntityFrameworkCore` | MIT | ✅ |

---

## Modül 1: Identity

### ER Diyagramı

```mermaid
erDiagram
    ApplicationUser {
        uuid id PK
        string user_name UK
        string normalized_user_name UK
        string email UK
        string normalized_email UK
        string password_hash
        string first_name
        string last_name
        string phone_number
        date birth_date
        string avatar_storage_key
        boolean is_deleted
        timestamptz created_at
        timestamptz updated_at
    }

    ApplicationRole {
        uuid id PK
        string name UK
        string normalized_name UK
    }

    ApplicationUserRole {
        uuid user_id FK
        uuid role_id FK
    }

    ConsentRecord {
        uuid id PK
        uuid user_id FK
        string consent_type
        string consent_version
        boolean is_granted
        string ip_address
        string user_agent
        timestamptz created_at
    }

    ApplicationUser ||--o{ ApplicationUserRole : "sahiptir"
    ApplicationRole ||--o{ ApplicationUserRole : "atanmış"
    ApplicationUser ||--o{ ConsentRecord : "verir"
```

### Tablo Açıklamaları

**`ApplicationUser`** — ASP.NET Core Identity'nin `IdentityUser<Guid>`'ını miras alır. `first_name`, `last_name`, `birth_date`, `avatar_storage_key` gibi uygulama alanları eklenir. Domain katmanı bu tabloya hiç bağımlı değildir; diğer modüller yalnızca `user_id uuid` tutar.

**`ApplicationRole`** — `IdentityRole<Guid>`. Roller: `Admin`, `Staff`, `Customer`.

**`ConsentRecord`** — KVKK ve çerez onay kayıtları. `consent_type`: `Kvkk | Cookie | Marketing`. Onay verildiğinde `is_granted=true`, geri alındığında yeni satır `is_granted=false` olarak eklenir (mevcut satır değiştirilmez — denetim izine sahip append-only log).

### Kilit Kararlar

- `ApplicationUser` **Domain katmanında referans edilmez**. Domain entity'leri yalnızca `UserId (Guid)` tutar. `ApplicationUser` → `Infrastructure` katmanında yaşar.
- `is_deleted` ile soft delete — silinmiş kullanıcılar giriş yapamaz ama siparişleri, yorumları görünür kalır.
- Tüm ASP.NET Identity tabloları (`UserClaims`, `UserLogins`, `UserTokens`, `RoleClaims`) standart şemada oluşturulur; burada gösterilmemiştir.

---

## Modül 2: Catalog

### ER Diyagramı

```mermaid
erDiagram
    Category {
        uuid id PK
        uuid parent_category_id FK
        string image_storage_key
        int sort_order
        boolean is_active
        boolean is_deleted
        timestamptz created_at
        timestamptz updated_at
    }

    CategoryTranslation {
        uuid id PK
        uuid category_id FK
        string locale
        string name
        string slug UK
        text description
        string meta_title
        string meta_description
    }

    Product {
        uuid id PK
        uuid category_id FK
        string product_type
        boolean pre_order_enabled
        int estimated_production_days
        decimal base_price
        string currency
        int sort_order
        boolean is_active
        boolean is_deleted
        timestamptz created_at
        timestamptz updated_at
    }

    ProductTranslation {
        uuid id PK
        uuid product_id FK
        string locale
        string name
        string slug UK
        text description
        string meta_title
        string meta_description
    }

    ProductVariant {
        uuid id PK
        uuid product_id FK
        string sku UK
        string option_name
        string option_value
        decimal price
        string currency
        boolean is_active
        int sort_order
        timestamptz created_at
        timestamptz updated_at
    }

    ProductImage {
        uuid id PK
        uuid product_id FK
        uuid product_variant_id FK
        string storage_key
        string alt_text_tr
        string alt_text_en
        int sort_order
        boolean is_primary
        timestamptz created_at
    }

    Tag {
        uuid id PK
        string name UK
        string slug UK
    }

    ProductTag {
        uuid product_id FK
        uuid tag_id FK
    }

    Collection {
        uuid id PK
        string slug UK
        boolean is_active
        int sort_order
        boolean is_deleted
        timestamptz created_at
        timestamptz updated_at
    }

    CollectionTranslation {
        uuid id PK
        uuid collection_id FK
        string locale
        string name
        text description
    }

    CollectionProduct {
        uuid collection_id FK
        uuid product_id FK
        int sort_order
    }

    Category ||--o{ Category : "alt kategori"
    Category ||--o{ CategoryTranslation : "çevirisi"
    Category ||--o{ Product : "içerir"
    Product ||--o{ ProductTranslation : "çevirisi"
    Product ||--o{ ProductVariant : "varyantı"
    Product ||--o{ ProductImage : "görseli"
    ProductVariant ||--o{ ProductImage : "görseli"
    Product ||--o{ ProductTag : "etiketli"
    Tag ||--o{ ProductTag : "etiket"
    Collection ||--o{ CollectionTranslation : "çevirisi"
    Collection ||--o{ CollectionProduct : "içerir"
    Product ||--o{ CollectionProduct : "dahil"
```

### Tablo Açıklamaları

**`Product.product_type`** — `Unique` (tek el yapımı, yalnızca 1 adet) | `Multiple` (çok adetli üretim).

**`ProductTranslation.slug`** — `(locale, slug)` kombinasyonu unique. `/tr/urunler/mavi-kase` ve `/en/products/blue-bowl` aynı ürünün farklı slug'ları olabilir.

**`ProductVariant`** — Opsiyonel. Renk/boyut gibi seçenekler için. `sku` tüm varyantlarda global unique.

**`ProductImage.alt_text_tr/en`** — Görsel alt metni doğrudan iki dil olarak saklanır (translation tablosu yerine — sadelik açısından).

**`Collection`** — Özel kürasyon koleksiyonları (ör. "Yeni Sezon", "El Yapımı Serisi"). Kategori hiyerarşisinden bağımsız.

### Kilit Kararlar

- **Slug'lar çeviri tablosunda** — `slug` dil başına farklı olabilir ve her locale için unique constraint gerekir.
- `ProductImage.product_variant_id` nullable — variant görseli veya genel ürün görseli olabilir.
- `estimated_production_days` nullable — yalnızca `pre_order_enabled=true` olduğunda anlamlı.

### İndeksler

| Tablo | İndeks | Gerekçe |
|---|---|---|
| `category_translation` | `(locale, slug)` UNIQUE | URL çözümlemesi |
| `product_translation` | `(locale, slug)` UNIQUE | URL çözümlemesi |
| `product` | `(category_id, is_deleted, is_active)` | Kategori ürün listesi |
| `product` | `(product_type, is_active)` | Tür filtresi |
| `product_variant` | `(product_id, is_active)` | Varyant listeleme |
| `product_image` | `(product_id, is_primary)` | Öne çıkan görsel |
| `collection_translation` | `(locale, slug)` UNIQUE | URL çözümlemesi |

---

## Modül 3: Inventory

### ER Diyagramı

```mermaid
erDiagram
    StockItem {
        uuid id PK
        uuid product_id UK
        uuid product_variant_id UK
        int quantity_on_hand
        int quantity_reserved
        timestamptz created_at
        timestamptz updated_at
        int xmin
    }

    StockReservation {
        uuid id PK
        uuid stock_item_id FK
        uuid cart_id
        uuid order_id
        int quantity
        string status
        timestamptz expires_at
        timestamptz created_at
        timestamptz updated_at
    }

    StockMovement {
        uuid id PK
        uuid stock_item_id FK
        string movement_type
        int quantity
        uuid reference_id
        string reference_type
        string note
        uuid actor_id
        timestamptz created_at
    }

    StockItem ||--o{ StockReservation : "rezervasyonlar"
    StockItem ||--o{ StockMovement : "hareketler"
```

### Tablo Açıklamaları

**`StockItem`** — Her `Product` veya `ProductVariant` için tek bir stok satırı. `quantity_on_hand - quantity_reserved >= 0` CHECK kısıtı ile negatif stok engellenir.

**`StockReservation.status`** — `Active | Expired | Consumed | Released`

**`StockMovement.movement_type`** — `Received | Sale | Return | Adjustment | Reserved | Released` — append-only defter/ledger; satır silinmez, güncellenmez.

### Kilit Kararlar: Tek Seferlik Ürün Garantisi

> [!IMPORTANT]
> `product_type = 'Unique'` olan bir ürünün aynı anda iki kişiye rezerve edilememesi için **çok katmanlı koruma** uygulanır:

1. **Satır kilidi (SELECT FOR UPDATE):** Rezervasyon transaction'ında `StockItem` satırı `SELECT ... FOR UPDATE` ile kilitlenir — eş zamanlı iki transaction aynı anda devam edemez.
2. **Partial unique index:** `CREATE UNIQUE INDEX ON stock_reservation (stock_item_id) WHERE status = 'Active'` — Unique ürünlerde DB seviyesinde yalnızca bir aktif rezervasyona izin verir.
3. **CHECK kısıtı:** `quantity_on_hand - quantity_reserved >= 0` — Rezervasyon tüketilmeden stok 0'ın altına düşemez.
4. **`xmin` concurrency token:** `StockItem` güncellemeleri optimistic concurrency ile korunur; eski değerle yapılan güncelleme reddedilir.

Gerekçe: Uygulama katmanı retry mekanizması olabilir ama "en az bir" garanti DB seviyesinde verilmelidir. Exclusive lock + partial unique index birlikte TOCTOU (time-of-check-to-time-of-use) sorununu elimine eder.

### İndeksler

| Tablo | İndeks | Gerekçe |
|---|---|---|
| `stock_item` | `(product_id)` UNIQUE WHERE `product_variant_id IS NULL` | Varyantsız ürün stoku |
| `stock_item` | `(product_variant_id)` UNIQUE WHERE `product_variant_id IS NOT NULL` | Varyantlı stok |
| `stock_reservation` | `(stock_item_id)` UNIQUE PARTIAL WHERE `status = 'Active'` (Unique ürün için) | Çift rezervasyon engeli |
| `stock_reservation` | `(status, expires_at)` | BackgroundService: süresi dolan rezervasyonları sil |
| `stock_reservation` | `(cart_id)` | Sepet bazlı rezervasyon sorgusu |

---

## Modül 4: Cart

### ER Diyagramı

```mermaid
erDiagram
    Cart {
        uuid id PK
        uuid user_id
        string guest_token UK
        timestamptz expires_at
        timestamptz created_at
        timestamptz updated_at
    }

    CartItem {
        uuid id PK
        uuid cart_id FK
        uuid product_id FK
        uuid product_variant_id FK
        int quantity
        decimal unit_price_snapshot
        string currency
        timestamptz created_at
        timestamptz updated_at
    }

    Cart ||--|{ CartItem : "içerir"
```

### Tablo Açıklamaları

**`Cart`** — `user_id` nullable → misafir sepeti. `guest_token` (UUID) tarayıcı cookie'sinde saklanır. Üye giriş yaptığında misafir sepeti birleştirilir.

**`CartItem.unit_price_snapshot`** — Sepete eklendiği andaki fiyat kaydedilir; ödeme sırasında güncel fiyatla karşılaştırılır, değişmişse kullanıcı uyarılır.

### Kilit Kararlar

- Sepet `(product_id, product_variant_id)` kombinasyonu için unique değil — uygulama katmanı duplicate kontrolü yapar (aynı ürün → quantity arttır).
- `expires_at` → BackgroundService terk edilmiş sepetleri temizler ve stok rezervasyonlarını serbest bırakır.

---

## Modül 5: Orders

### ER Diyagramı

```mermaid
erDiagram
    Address {
        uuid id PK
        uuid user_id
        string first_name
        string last_name
        string phone
        string address_line1
        string address_line2
        string city
        string district
        string postal_code
        string country
        boolean is_default
        boolean is_deleted
        timestamptz created_at
        timestamptz updated_at
    }

    Order {
        uuid id PK
        uuid user_id FK
        uuid custom_order_request_id FK
        string order_number UK
        string status
        decimal subtotal
        decimal shipping_cost
        decimal discount_amount
        decimal gift_card_amount
        decimal total_amount
        string currency
        boolean is_gift_wrapped
        string gift_note
        string shipping_first_name
        string shipping_last_name
        string shipping_phone
        string shipping_address_line1
        string shipping_address_line2
        string shipping_city
        string shipping_district
        string shipping_postal_code
        string shipping_country
        timestamptz created_at
        timestamptz updated_at
        int xmin
    }

    OrderItem {
        uuid id PK
        uuid order_id FK
        uuid product_id FK
        uuid product_variant_id FK
        string product_name_snapshot
        string variant_name_snapshot
        string image_url_snapshot
        decimal unit_price_snapshot
        string currency
        int quantity
        decimal total_price
    }

    OrderStatusHistory {
        uuid id PK
        uuid order_id FK
        string from_status
        string to_status
        string note
        uuid actor_id
        timestamptz created_at
    }

    Shipment {
        uuid id PK
        uuid order_id FK
        string carrier_name
        string tracking_number
        string tracking_url
        string status
        timestamptz shipped_at
        timestamptz delivered_at
        timestamptz created_at
        timestamptz updated_at
    }

    Order ||--|{ OrderItem : "içerir"
    Order ||--o{ OrderStatusHistory : "geçmişi"
    Order ||--o{ Shipment : "kargosu"
```

### Tablo Açıklamaları

**`Order.order_number`** — İnsan tarafından okunabilir sipariş numarası: `SRM-2026-00001`. DB sequence + yıl ile üretilir.

**`Order.status`** — `PendingPayment | PaymentFailed | Processing | InProduction | Shipped | Delivered | Cancelled | Refunded`

**`OrderItem`** — `product_name_snapshot`, `variant_name_snapshot`, `unit_price_snapshot`, `image_url_snapshot` alanları; ürün silinse veya fiyatı değişse bile sipariş geçmişi bozulmaz.

**`Order` adres alanları** — Fatura/kargo adresi sipariş anında snapshot olarak Order tablosuna yazılır. `Address` tablosu yalnızca kullanıcının kayıtlı adreslerini tutar; siparişler buraya FK ile bağlı değildir (adres silinse sipariş etkilenmesin).

**`Shipment.status`** — `Preparing | Shipped | InTransit | Delivered | Returned`

### Kilit Kararlar

- **Adres snapshot**: Sipariş kalıcı kayıt niteliğindedir. Kullanıcı adresini değiştirdiğinde eski sipariş etkilenmemelidir.
- **`OrderItem.product_id` FK**: Ürün silinse bile (`is_deleted=true`) OrderItem'lar saklanır — `Restrict` ile cascade delete engeli.
- **`xmin` concurrency**: Eş zamanlı sipariş durumu güncellemelerini engeller.

---

## Modül 6: Payments

### ER Diyagramı

```mermaid
erDiagram
    Payment {
        uuid id PK
        uuid order_id FK
        uuid booking_id FK
        decimal amount
        string currency
        string status
        string provider
        string iyzico_token
        string iyzico_payment_id UK
        string conversation_id UK
        string failure_reason
        timestamptz paid_at
        timestamptz created_at
        timestamptz updated_at
        int xmin
    }

    PaymentEvent {
        uuid id PK
        uuid payment_id FK
        string event_type
        text raw_payload
        string remote_ip
        timestamptz received_at
        timestamptz processed_at
    }

    Payment ||--o{ PaymentEvent : "olayları"
```

### Tablo Açıklamaları

**`Payment.status`** — `Pending | Authorized | Paid | Failed | Refunded | PartiallyRefunded | Cancelled`

**`Payment.iyzico_payment_id`** UNIQUE — iyzico'nun döndürdüğü ödeme ID'si. Idempotent callback işleme için: aynı `iyzico_payment_id` ile gelen ikinci callback göz ardı edilir.

**`Payment.conversation_id`** UNIQUE — Her ödeme başlatma isteğinde üretilen UUID. iyzico bu değeri callback'te geri döndürür; ödemeyi sipariş ile eşleştirmek için kullanılır.

**`PaymentEvent`** — iyzico'dan gelen tüm callback ve webhook'lar ham haliyle kaydedilir. İşlenip işlenmediği `processed_at` ile takip edilir. Yeniden işleme (replay) için kullanılabilir.

> [!CAUTION]
> **Kart verisi hiçbir şekilde saklanmaz.** iyzico Checkout Form yöntemi kullanılır; kart verileri yalnızca iyzico altyapısında kalır. `Payment` tablosunda yalnızca token ve işlem ID'leri tutulur.

### Kilit Kararlar

- **iyzico callback antiforgery muafiyeti (Faz 4 notu):** `[IgnoreAntiforgeryToken]` attribute'u iyzico callback controller action'ına eklenmeli. Güvenlik yalnızca sunucu-sunucu doğrulamayla (iyzico signature kontrolü) sağlanır. Global `AutoValidateAntiforgeryTokenAttribute` filtresi dışarıdan gelen POST isteklerini bloklar — callback endpoint bunun dışında tutulmalı.
- `booking_id` nullable — randevu ödemelerinde Order olmaz.

---

## Modül 7: CustomOrders

### ER Diyagramı

```mermaid
erDiagram
    CustomOrderRequest {
        uuid id PK
        uuid user_id
        string guest_email
        string guest_name
        string guest_phone
        text description
        string status
        uuid linked_order_id FK
        timestamptz created_at
        timestamptz updated_at
    }

    CustomOrderQuote {
        uuid id PK
        uuid custom_order_request_id FK
        string quote_number UK
        decimal amount
        string currency
        timestamptz valid_until
        text note
        string status
        timestamptz created_at
        timestamptz updated_at
    }

    CustomOrderAttachment {
        uuid id PK
        uuid custom_order_request_id FK
        string storage_key
        string original_file_name
        string content_type
        int file_size_bytes
        timestamptz created_at
    }

    CustomOrderStatusHistory {
        uuid id PK
        uuid custom_order_request_id FK
        string from_status
        string to_status
        string note
        uuid actor_id
        timestamptz created_at
    }

    CustomOrderRequest ||--o{ CustomOrderQuote : "teklifleri"
    CustomOrderRequest ||--o{ CustomOrderAttachment : "ekleri"
    CustomOrderRequest ||--o{ CustomOrderStatusHistory : "geçmişi"
```

### Durum Geçişleri (spec 6.2)

`PendingReview → UnderReview → QuoteSent → QuoteApproved / QuoteRejected → InProduction → ReadyToShip → Completed`

İptal herhangi bir aşamada: `→ Cancelled`

**`CustomOrderRequest.linked_order_id`** — Teklif onaylandığında (`QuoteApproved`) bir `Order` oluşturulur ve `linked_order_id` ile bağlanır. Ayrıca `Order.custom_order_request_id` da set edilir.

**`CustomOrderQuote.status`** — `Draft | Sent | Accepted | Rejected | Expired`

---

## Modül 8: Bookings

### ER Diyagramı

```mermaid
erDiagram
    Location {
        uuid id PK
        string name
        string address
        string city
        boolean is_active
        timestamptz created_at
        timestamptz updated_at
    }

    Service {
        uuid id PK
        uuid location_id FK
        string payment_mode
        string deposit_type
        decimal deposit_amount
        string currency
        boolean requires_approval
        int cancellation_hours
        int default_capacity
        int duration_minutes
        boolean is_active
        int sort_order
        boolean is_deleted
        timestamptz created_at
        timestamptz updated_at
    }

    ServiceTranslation {
        uuid id PK
        uuid service_id FK
        string locale
        string name
        text description
        string meta_title
    }

    AvailabilityRule {
        uuid id PK
        uuid service_id FK
        int day_of_week
        time start_time
        time end_time
        boolean is_active
    }

    AvailabilityException {
        uuid id PK
        uuid service_id FK
        date exception_date
        boolean is_blocked
        time start_time
        time end_time
        string note
    }

    Session {
        uuid id PK
        uuid service_id FK
        uuid location_id FK
        timestamptz starts_at
        timestamptz ends_at
        int capacity
        int booked_count
        boolean is_active
        timestamptz created_at
        timestamptz updated_at
        int xmin
    }

    Booking {
        uuid id PK
        uuid session_id FK
        uuid user_id
        uuid payment_id FK
        string guest_email
        string guest_name
        string guest_phone
        int party_size
        string status
        boolean deposit_paid
        text notes
        timestamptz cancelled_at
        string cancellation_reason
        timestamptz created_at
        timestamptz updated_at
    }

    Location ||--o{ Service : "hizmetleri"
    Location ||--o{ Session : "oturumları"
    Service ||--o{ ServiceTranslation : "çevirisi"
    Service ||--o{ AvailabilityRule : "müsaitlik kuralı"
    Service ||--o{ AvailabilityException : "istisna"
    Service ||--o{ Session : "oturumları"
    Session ||--o{ Booking : "rezervasyonları"
```

### Tablo Açıklamaları

**`Service.payment_mode`** — `Full | Deposit | None`

**`Service.deposit_type`** — `Fixed | Percentage` (yalnızca `payment_mode = 'Deposit'` olduğunda)

**`Session`** — Somut tarih/saat dilimi. Admin veya BackgroundService tarafından `AvailabilityRule`'lardan üretilir. `capacity` ve `booked_count` anlık durumu tutar.

**`Booking.status`** — `PendingPayment | PendingApproval | Confirmed | CancelledByUser | CancelledByAdmin | NoShow | Completed`

### Kilit Kararlar: Çakışma ve Kontenjan Garantisi

> [!IMPORTANT]
> İki katmanlı DB garantisi:

**1. Çakışma önleme (btree_gist exclusion constraint):**
```sql
ALTER TABLE session
  ADD CONSTRAINT session_no_overlap
  EXCLUDE USING gist (
    service_id WITH =,
    tstzrange(starts_at, ends_at, '[)') WITH &&
  );
```
Aynı hizmet için çakışan zaman dilimlerinde birden fazla Session oluşturulamaz.

**2. Kontenjan garantisi:**
- `booked_count <= capacity` CHECK kısıtı
- Booking oluşturulurken `Session` satırı `SELECT FOR UPDATE` ile kilitlenir, `booked_count` arttırılır

**`xmin` concurrency token** — `Session.booked_count` güncellemeleri optimistic concurrency ile korunur.

### İndeksler

| Tablo | İndeks | Gerekçe |
|---|---|---|
| `session` | `(service_id, starts_at)` | Tarih aralığı sorgusu |
| `session` | `(starts_at, ends_at)` | Takvim görünümü |
| `booking` | `(session_id, status)` | Kontenjan hesabı |
| `booking` | `(user_id, status)` | Kullanıcı randevuları |

---

## Modül 9: GiftCards

### ER Diyagramı

```mermaid
erDiagram
    GiftCard {
        uuid id PK
        uuid issued_to_user_id FK
        string code_hash
        string last_four_chars
        decimal initial_balance
        decimal current_balance
        string currency
        boolean is_active
        timestamptz expires_at
        timestamptz created_at
        timestamptz updated_at
        int xmin
    }

    GiftCardTransaction {
        uuid id PK
        uuid gift_card_id FK
        uuid order_id FK
        string transaction_type
        decimal amount
        decimal balance_after
        timestamptz created_at
    }

    DiscountCode {
        uuid id PK
        string code UK
        string discount_type
        decimal value
        string currency
        decimal min_order_amount
        int max_usage_count
        int usage_count
        timestamptz valid_from
        timestamptz valid_until
        boolean is_active
        timestamptz created_at
        timestamptz updated_at
    }

    DiscountRedemption {
        uuid id PK
        uuid discount_code_id FK
        uuid order_id FK
        uuid user_id
        decimal discount_amount
        timestamptz created_at
    }

    GiftCard ||--o{ GiftCardTransaction : "hareketleri"
    DiscountCode ||--o{ DiscountRedemption : "kullanımları"
```

### Tablo Açıklamaları

**`GiftCard.code_hash`** — Hediye çeki kodu `HMAC-SHA256` ile hash'lenerek saklanır. `last_four_chars` yalnızca görüntüleme için. **Düz kod DB'de hiçbir zaman tutulmaz.**

**`GiftCardTransaction.transaction_type`** — `Credit | Debit`

**`GiftCard.current_balance`** — `xmin` optimistic concurrency ile korunur. Aynı çekin eş zamanlı iki siparişte kullanılması engellenir.

**`DiscountCode.discount_type`** — `Percentage | FixedAmount`

### Kilit Kararlar

- `GiftCardTransaction` append-only defter — silme/güncelleme yok. `balance_after` her harekette kaydedilir → tutarlılık denetimi kolaylaşır.
- Hediye çeki kodu doğrulaması: `HMAC(girilen kod, secret key)` → hash → DB sorgusu. Secret key `user-secrets`'ta.

---

## Modül 10: Reviews

### ER Diyagramı

```mermaid
erDiagram
    Review {
        uuid id PK
        uuid product_id FK
        uuid user_id FK
        uuid order_item_id FK
        int rating
        string title
        text body
        string status
        uuid reviewed_by_admin_id
        timestamptz reviewed_at
        boolean is_deleted
        timestamptz created_at
        timestamptz updated_at
    }

    ReviewImage {
        uuid id PK
        uuid review_id FK
        string storage_key
        string alt_text
        int sort_order
    }

    Review ||--o{ ReviewImage : "görselleri"
```

### Tablo Açıklamaları

**`Review.status`** — `Pending | Approved | Rejected`

**`Review.order_item_id`** — Doğrulanmış satın alma. Yorum yapılabilmesi için kullanıcının o ürünü sipariş etmiş olması gerekir (application katmanında kontrol).

**`(user_id, product_id)` UNIQUE kısıtı** — Bir kullanıcı bir ürüne yalnızca bir yorum yapabilir.

---

## Modül 11: Favorites

### ER Diyagramı

```mermaid
erDiagram
    Favorite {
        uuid id PK
        uuid user_id FK
        uuid product_id FK
        timestamptz created_at
    }
```

**`(user_id, product_id)` UNIQUE kısıtı** — Aynı ürün iki kez favorilere eklenemez.

---

## Modül 12: Notifications

### ER Diyagramı

```mermaid
erDiagram
    BackInStockSubscription {
        uuid id PK
        uuid product_id FK
        uuid product_variant_id FK
        uuid user_id
        string guest_email
        boolean is_notified
        timestamptz notified_at
        timestamptz created_at
    }

    EmailOutbox {
        uuid id PK
        string to_address
        string subject
        text html_body
        text plain_text_body
        string locale
        string status
        int attempts
        timestamptz last_attempt_at
        timestamptz scheduled_at
        timestamptz sent_at
        text last_error
        timestamptz created_at
        timestamptz updated_at
    }
```

### Tablo Açıklamaları

**`EmailOutbox.status`** — `Pending | Sent | Failed | Cancelled`

**`EmailOutbox`** — E-postalar `Pending` olarak eklenir, `BackgroundService` bunları toplu işler, başarısız olanları `attempts` sayısı limiti dolana kadar yeniden dener.

**`BackInStockSubscription`** — `(product_id, product_variant_id, user_id)` veya `(product_id, product_variant_id, guest_email)` unique. Stok gelince `BackgroundService` tetikler, bildirim e-postası `EmailOutbox`'a yazılır.

---

## Modül 13: Content

### ER Diyagramı

```mermaid
erDiagram
    Page {
        uuid id PK
        string slug UK
        boolean is_published
        timestamptz published_at
        boolean is_deleted
        timestamptz created_at
        timestamptz updated_at
    }

    PageTranslation {
        uuid id PK
        uuid page_id FK
        string locale
        string title
        text body
        string meta_title
        string meta_description
    }

    BlogPost {
        uuid id PK
        uuid author_id FK
        string featured_image_storage_key
        boolean is_published
        timestamptz published_at
        boolean is_deleted
        timestamptz created_at
        timestamptz updated_at
    }

    BlogPostTranslation {
        uuid id PK
        uuid blog_post_id FK
        string locale
        string title
        string slug UK
        text excerpt
        text body
        string meta_title
        string meta_description
    }

    GalleryItem {
        uuid id PK
        string storage_key
        int sort_order
        boolean is_published
        boolean is_deleted
        timestamptz created_at
        timestamptz updated_at
    }

    GalleryItemTranslation {
        uuid id PK
        uuid gallery_item_id FK
        string locale
        string title
        string caption
    }

    Page ||--o{ PageTranslation : "çevirisi"
    BlogPost ||--o{ BlogPostTranslation : "çevirisi"
    GalleryItem ||--o{ GalleryItemTranslation : "çevirisi"
```

### İndeksler

| Tablo | İndeks | Gerekçe |
|---|---|---|
| `page` | `(slug)` UNIQUE | URL çözümlemesi |
| `blog_post_translation` | `(locale, slug)` UNIQUE | URL çözümlemesi |
| `blog_post` | `(is_published, published_at DESC)` | Blog listesi sorgusu |

---

## Modül 14: Audit

### ER Diyagramı

```mermaid
erDiagram
    AuditLog {
        uuid id PK
        uuid actor_id
        string actor_email
        string action
        string entity_type
        string entity_id
        jsonb old_values
        jsonb new_values
        string ip_address
        string user_agent
        timestamptz created_at
    }

    SiteSetting {
        uuid id PK
        string key UK
        string value
        string description
        uuid updated_by_admin_id
        timestamptz updated_at
    }
```

### Tablo Açıklamaları

**`AuditLog.action`** — `Created | Updated | Deleted | StatusChanged | LoginSuccess | LoginFailed`

**`AuditLog`** — Append-only. Silinmez, güncellenmez. `actor_id` nullable (sistem işlemleri için).

**`SiteSetting`** — Anahtar/değer çifti. Örnek anahtarlar: `booking.reservation_expiry_minutes`, `cart.expiry_hours`, `review.require_purchase`. Uygulama başlangıcında ve cache TTL ile okunur.

### İndeksler

| Tablo | İndeks | Gerekçe |
|---|---|---|
| `audit_log` | `(entity_type, entity_id)` | Varlık bazlı denetim sorgusu |
| `audit_log` | `(actor_id, created_at DESC)` | Kullanıcı aktivite geçmişi |
| `audit_log` | `(created_at DESC)` | Zaman bazlı log taraması |
| `site_setting` | `(key)` UNIQUE | Anahtar bazlı okuma |

---

## Modüller Arası İlişkiler (Özet)

```mermaid
flowchart LR
    Identity["Identity\nApplicationUser"] --> Cart
    Identity --> Order["Orders\nOrder"]
    Identity --> Review["Reviews\nReview"]
    Identity --> Favorite["Favorites"]
    Identity --> Booking["Bookings\nBooking"]
    Identity --> CustomOrder["CustomOrders"]
    Identity --> Content["Content\nBlogPost"]

    Catalog["Catalog\nProduct"] --> Inventory["Inventory\nStockItem"]
    Catalog --> CartItem["Cart\nCartItem"]
    Catalog --> OrderItem["Orders\nOrderItem"]
    Catalog --> Review
    Catalog --> Favorite
    Catalog --> BackInStock["Notifications\nBackInStockSubscription"]

    Order --> Payment["Payments\nPayment"]
    Order --> GiftCardTx["GiftCards\nGiftCardTransaction"]
    Order --> DiscountRedemption["GiftCards\nDiscountRedemption"]

    Booking --> Payment
    CustomOrder --> Order
```

---

## Aşama B Hazırlık: Test Veritabanı SQL

Aşama B'de entegrasyon testleri `seramik_test` veritabanına karşı koşacak. Aşağıdaki SQL'i `psql -U postgres` ile çalıştırın:

```sql
-- Test veritabanı kullanıcı zaten varsa (seramik_app) yenisine gerek yok
CREATE DATABASE seramik_test
  OWNER seramik_app
  ENCODING 'UTF8'
  LC_COLLATE 'Turkish_Turkey.1254'
  LC_CTYPE 'Turkish_Turkey.1254'
  TEMPLATE template0;

GRANT ALL PRIVILEGES ON DATABASE seramik_test TO seramik_app;

\c seramik_test
CREATE EXTENSION IF NOT EXISTS btree_gist;
```

Sonra test projesine user-secrets bağlantısı:
```powershell
dotnet user-secrets set "ConnectionStrings:Test" "Host=localhost;Port=5432;Database=seramik_test;Username=seramik_app;Password=seyma" --project backend/src/Seramik.Api/Seramik.Api.csproj
```

---

## Aşama B Özeti (Onay Sonrası Yapılacaklar)

1. **NuGet paketleri:** `EFCore.NamingConventions`, `Microsoft.AspNetCore.Identity.EntityFrameworkCore`
2. **Domain entity'leri** — `Seramik.Domain/Modules/<Modul>/` klasörlerinde
3. **`IAppDbContext` arayüzü** — Application katmanında
4. **`AppDbContext : IdentityDbContext<ApplicationUser, ApplicationRole, Guid>`** — Infrastructure'da
5. **IEntityTypeConfiguration'lar** — Modül klasörlerine göre ayrılmış
6. **`MemoryCacheService`** — `ICacheService` implementasyonu
7. **İlk migration** — Tüm modüller
8. **Seed:** Admin/Staff/Customer rolleri, örnek kategori/ürün (TR+EN), örnek hizmet/mekân
9. **Entegrasyon testleri:** Stok yarışı, randevu çakışması, kontenjan, benzersizlik
