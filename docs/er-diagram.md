# Seramik E-Ticaret ve Randevu Sistemi — Kapsamlı Veritabanı Şeması ve Tasarım Dokümanı

> [!IMPORTANT]
> Bu belge veritabanının mimari şemasını, Mermaid ER diyagramlarını, detaylı tablo tanımlarını, kilit tasarım ve concurrency kararlarını, CHECK kısıtlarını ve KVKK anonimleştirme/saklama matrisini içerir.
> Şemanın tam DDL çıktısı migration'dan üretilmiş olarak `docs/schema.sql` dosyasında yer almaktadır.

---

## 1. Mimari Tasarım İlkeleri ve Kararlar

| Karar | Uygulama | Açıklama |
|---|---|---|
| **Birincil Anahtar** | `uuid` | C#'ta `Guid.CreateVersion7()` (zaman sıralı, B-Tree index ve clustering dostu) |
| **Para Birimi** | `numeric(12,2)` + `currency varchar(3)` | Finansal yuvarlama hatası önlenir, varsayılan `TRY` |
| **Zaman Tipi** | `timestamptz` | PostgreSQL UTC formatında saklanır; frontend `Europe/Istanbul` yerelinde görüntüler |
| **Enum Tipleri** | `varchar(50)` | Veritabanında okunabilir metin saklanır; C# enum'larına map edilir |
| **İsimlendirme Standardı** | `snake_case` | `EFCore.NamingConventions` (Apache 2.0) ile şema tutarlı hale getirilmiştir. Identity tabloları dahil (`users`, `roles`, `user_roles`, `user_claims`, `user_logins`, `role_claims`, `user_tokens`) tamamı snake_case'tir |
| **Optimistic Concurrency** | `uint Version` (`xmin` rowversion) | `Booking`, `StockReservation`, `DiscountCode`, `CustomOrderRequest`, `CustomOrderQuote`, `Payment`, `GiftCard`, `Order` tablolarında |
| **Cascade Delete** | **KAPALI** (`DeleteBehavior.Restrict`) | İstisna: yalnızca `CartItem -> Cart` cascade delete'tir. Tüm diğer varlıklarda veri bütünlüğü için Restrict kullanılır |
| **Soft Delete & Query Filters** | Varlığa özgü | `Category`, `Product`, `Service`, `Review`, `Page`, `BlogPost`, `GalleryItem`. **ApplicationUser (`users`) üzerinde global filtre YOKTUR** |
| **Veri Erişimi** | `IAppDbContext` | Generic repository kullanılmaz; Application katmanı arayüzü ile yönetilir |

---

## 2. Kritik Tasarım Soruları ve Yanıtları

### a) Tek Seferlik Parçanın Çift Rezervasyonu Nasıl Engelleniyor?
Tek seferlik el yapımı parçalarda (`ProductType.Unique`) aynı stoğun eşzamanlı olarak iki müşteriye rezerve edilmesini engellemek için `StockReservation` tablosuna `is_exclusive (bool)` kolonu eklenmiş ve PostgreSQL seviyesinde **kısmi benzersiz dizin (partial unique index)** tanımlanmıştır:
```sql
CREATE UNIQUE INDEX ix_stock_reservations_exclusive 
ON stock_reservations (stock_item_id) 
WHERE (status = 'Active' AND is_exclusive = true);
```
**Gerekçe:** İkinci aktif rezervasyon talebi anında SQL state `23505` (unique violation) alır.

### b) Concurrency Token (xmin) Kararları ve Gerekçeleri
- **Booking (`uint Version` - xmin):** GEREKLİ. Seans rezervasyonu onaylanırken, iptal edilirken veya admin tarafından değiştirilirken oluşabilecek çakışmaları engeller.
- **StockReservation (`uint Version` - xmin):** GEREKLİ. Süresi dolup arka planda serbest bırakılan rezervasyon ile ödemesi tamamlanıp stoğu tüketilen (`Consumed`) rezervasyon arasındaki yarış durumunu önler.
- **DiscountCode (`uint Version` - xmin):** GEREKLİ. `usage_count` sayacının yüksek trafikli kampanya anlarında aşımını önler.
- **CustomOrderRequest ve CustomOrderQuote (`uint Version` - xmin):** GEREKLİ. Müşteri onayı ile atölye sahibinin fiyat revizyonu arasındaki eşzamanlı çakışmaları önler.

### c) CHECK Kısıtlarının Tam Listesi
- **Envanter (StockItem):**
  - `CK_stock_item_quantity_on_hand_non_negative`: `quantity_on_hand >= 0`
  - `CK_stock_item_quantity_reserved_non_negative`: `quantity_reserved >= 0`
  - `CK_stock_item_quantity_reserved_within_on_hand`: `quantity_reserved <= quantity_on_hand`
  - `CK_stock_reservation_quantity_positive`: `quantity > 0`
  - `CK_stock_movement_quantity_non_zero`: `quantity <> 0`
- **Ödemeler (Payments & Refunds):**
  - `CK_payment_amount_positive`: `amount > 0`
  - `CK_payment_order_xor_booking`: `num_nonnulls(order_id, booking_id) = 1` *(Ödeme ya siparişe ya da randevuya ait olabilir)*
  - `CK_payment_refund_amount_positive`: `amount > 0`
- **Hediye Çekleri & İndirim:**
  - `CK_gift_card_initial_balance_positive`: `initial_balance > 0`
  - `CK_gift_card_current_balance_non_negative`: `current_balance >= 0`
  - `CK_gift_card_current_balance_within_initial`: `current_balance <= initial_balance`
  - `CK_gift_card_transaction_amount_positive`: `amount > 0`
  - `CK_gift_card_transaction_balance_after_non_negative`: `balance_after >= 0`
  - `CK_discount_code_value_positive`: `value > 0`
  - `CK_discount_code_usage_count_non_negative`: `usage_count >= 0`
  - `CK_discount_code_usage_within_limit`: `max_usage_count IS NULL OR usage_count <= max_usage_count`
  - `CK_discount_code_dates`: `valid_until IS NULL OR valid_from IS NULL OR valid_from < valid_until`
  - `CK_discount_redemption_amount_positive`: `discount_amount > 0`
- **Katalog:**
  - `CK_product_base_price_non_negative`: `base_price >= 0`
  - `CK_product_production_days_positive`: `estimated_production_days IS NULL OR estimated_production_days > 0`
  - `CK_product_variant_price_non_negative`: `price >= 0`
- **Sepet & Sipariş:**
  - `CK_cart_item_quantity_positive`: `quantity > 0`
  - `CK_cart_item_unit_price_non_negative`: `unit_price >= 0`
  - `CK_order_subtotal_non_negative`, `CK_order_shipping_cost_non_negative`, `CK_order_discount_amount_non_negative`, `CK_order_gift_card_amount_non_negative`, `CK_order_total_amount_non_negative`: `>= 0`
  - `CK_order_item_quantity_positive`: `quantity > 0`
  - `CK_order_item_unit_price_non_negative`: `unit_price_snapshot >= 0`
  - `CK_order_item_total_price_non_negative`: `total_price >= 0`
- **Randevu & Seans:**
  - `CK_service_price_non_negative`, `CK_service_deposit_amount_non_negative`: `>= 0`
  - `CK_service_default_capacity_positive`, `CK_service_duration_positive`: `> 0`
  - `CK_service_cancellation_hours_non_negative`: `>= 0`
  - `CK_session_capacity_positive`: `capacity > 0`
  - `CK_session_booked_count_non_negative`: `booked_count >= 0`
  - `CK_session_booked_count_within_capacity`: `booked_count <= capacity`
  - `CK_session_starts_before_ends`: `starts_at < ends_at`
  - `CK_booking_party_size_positive`: `party_size > 0`
  - `CK_booking_price_snapshot_non_negative`: `price_snapshot >= 0`
  - `CK_booking_deposit_snapshot_non_negative`: `deposit_amount_snapshot IS NULL OR deposit_amount_snapshot >= 0`
- **Yorumlar & Özel Sipariş:**
  - `CK_review_rating_range`: `rating >= 1 AND rating <= 5`
  - `CK_custom_order_quote_amount_positive`: `amount > 0`

### d) session_no_overlap Exclusion Kısıtının Çalışma Mantığı
```sql
ALTER TABLE sessions ADD CONSTRAINT session_no_overlap 
EXCLUDE USING gist (
    location_id WITH =,
    tstzrange(starts_at, ends_at, '[)') WITH &&
) WHERE (is_active = true AND location_id IS NOT NULL);
```
- `location_id` NULL olan online oturumlar kısıt dışıdır.
- `is_active = false` (iptal edilen seanslar) mekânı kilitlemez.
- Farklı mekânlardaki eşzamanlı oturumlara izin verilirken, aynı salondaki oturum çakışmaları engellenir.

### e) Hediye Çeki Mimarisi, Satışı ve Kriptografik Tasarımı
- **Satış Modellemesi:**
  - `OrderItem` tablosunda `item_kind` (`Product` / `GiftCard`), `gift_card_id`, `gift_card_recipient_email`, `gift_card_recipient_name` ve `gift_card_message` alanları bulunur.
  - Hediye çeki sipariş anında `GiftCard` tablosunda `Status = 'PendingActivation'` olarak oluşturulur.
  - Ödeme iyzico callback/webhook ile doğrulandığında hediye çeki `Active` durumuna geçer ve **kodu tam o anda üretilir**.
- **HMAC-SHA256 & Key Rotation:**
  - Kod veritabanında asla düz metin tutulmaz. `GiftCard:HmacKey` üzerinden HMAC-SHA256 ile hash'lenir (`code_hash varchar(128)`, UNIQUE).
  - Tabloya `hmac_key_version (smallint)` eklenmiştir. Anahtar döndürme (key rotation) yapıldığında eski çekler eski anahtar sürümüyle doğrulanır.
  > [!WARNING]
  > **Anahtar Yedekleme Uyarısı:** HMAC anahtarı kaybolursa mevcut hediye çeklerinin geçerliliği doğrulanamaz ve bakiye kullanılamaz hale gelir. `GiftCard:HmacKey` ortam değişkeni güvenli bir gizli anahtar kasasında (KMS/Key Vault) saklanmalı ve yedeklenmelidir.
- **Kod Üretimi:** Kriptografik güvenli RNG (`RandomNumberGenerator`), karışabilecek karakterler (`0, O, 1, I, L`) hariç tutularak Base32 formatında en az 80-bit entropi (16 karakter).
- **Doğrulama:** Sabit zamanlı karşılaştırma (`CryptographicOperations.FixedTimeEquals`).
- **E-Posta Güvenliği:** `EmailOutbox` tablosunda hediye çeki kodu gibi hassas veriler `sensitive_payload_protected` alanında ASP.NET Core Data Protection ile şifreli saklanır; e-posta başarıyla iletildikten sonra bu alan temizlenir.

### f) İade (Refund) Mimarisi ve Servis Kuralı
- Yeni `payment_refunds` tablosu eklenmiştir: `payment_id`, `amount`, `status`, `iyzico_refund_reference` (UNIQUE), `reason`, `requested_by_user_id`.
- **Servis Katmanı Kuralı:** Bir ödemeye ait onaylanmış veya bekleyen toplam iade tutarı (`SUM(amount)`), ilgili ödemenin ana tutarını (`Payment.Amount`) asla aşamaz:
  $$\sum \text{Refund.Amount} \le \text{Payment.Amount}$$

---

## 3. İleriki Fazlar İçin Kritik Uygulama Notları

1. **Faz 4 (Envanter & Rezervasyon & İade & iyzico):**
   - Stok rezervasyonu oluştururken aynı transaction'da süresi geçmiş (`ExpiresAt < now`) Active rezervasyonlar `Expired` yapılır, sonra yeni satır eklenir.
   - iyzico callback uç noktası `[IgnoreAntiforgeryToken]` ile korunup sunucu-sunucu `RetrieveCheckoutForm` sorgulaması ile doğrulanır.
   - **Webhook Notu:** Asenkron iyzico webhook endpoint'i şimdilik eklenmemiştir; bunun yerine callback doğrulaması ve 10+ dakikadır `Pending` olan ödemeleri iyzico'dan sorgulayan `PaymentReconciliationBackgroundService` güvence sağlar.
2. **Faz 6 (Seans & Randevu Kapasite):**
   - Kontenjan artırımı için atomik SQL komutu:
     ```sql
     UPDATE sessions 
     SET booked_count = booked_count + @partySize 
     WHERE id = @sessionId AND booked_count + @partySize <= capacity;
     ```
   - Süresi dolan (`ExpiresAt < now`) PendingPayment durumundaki rezervasyonlarda `booked_count` atomik olarak azaltılır.
3. **Faz 8 (Hediye Çeki Harcaması):**
   - Atomik bakiye düşümü:
     ```sql
     UPDATE gift_cards 
     SET current_balance = current_balance - @amount 
     WHERE id = @giftCardId AND is_active = true AND current_balance >= @amount;
     ```
   - Aynı transaction içinde `GiftCardTransaction` (ledger) kaydı.

---

## 4. KVKK Veri Minimizasyonu, Silme ve Anonimleştirme Politikası

> [!NOTE]
> Vergi Usul Kanunu (VUK), Türk Ticaret Kanunu (TTK) ve Elektronik Ticaretin Düzenlenmesi Hakkında Kanun kapsamındaki saklama süreleri **şirket mali müşaviri ve hukuk danışmanıyla teyit edilecek** şekilde kurgulanmıştır.

| Tablo / Veri | Kategori | Silinme / Anonimleştirme Eylemi | Yasal Saklama Gerekçesi / Notlar |
|---|---|---|---|
| **`users` (Identity)** | Temel Profil | Ad/Soyad: `"KVKK / ANONİM"`<br>E-posta: `"deleted_<guid>@deleted.invalid"`<br>Telefon, Avatar: `NULL` | Kimlik ayrıştırılır, geçmiş siparişlerle ilişki anonim ID üzerinden kalır. |
| **`user_logins` / `user_tokens`** | Oturum / Token | **TAMAMEN SİLİNİR** | Güvenlik ve erişim sıfırlanır. |
| **`user_claims`** | Yetki / İddia | **TAMAMEN SİLİNİR** | Kişiye özel tüm haklar iptal edilir. |
| **`addresses`** | Adres Defteri | **TAMAMEN SİLİNİR** | Kayıtlı ev/iş adres defteri silinir. |
| **`back_in_stock_subscriptions`** | Pazarlama | **TAMAMEN SİLİNİR** | Stok bildirim abonelikleri kaldırılır. |
| **`email_outboxes`** | İletişim Kaydı | Alıcı ve içerik temizlenir (`"[ANONİMLEŞTİRİLDİ]"`) | Kuyruk log bütünlüğü korunur, kişisel veri temizlenir. |
| **`custom_order_attachments`** | Dosya / Görsel | Fiziksel dosyalar diskten silinir; kayıt anonimleştirilir | Özel tasarım görselleri yok edilir. |
| **`reviews`** | İçerik | Yazar adı `"Anonim Kullanıcı"` yapılır; yorum yayında kalabilir | Deneyim bütünlüğü korunur. |
| **`bookings`** | Randevu Kaydı | `contact_name`, `contact_email`, `contact_phone` maskelenir/temizlenir | Seans doluluk geçmişi bozulmaz. |
| **`audit_logs`** | Denetim İzi | IP sıfırlanır (`0.0.0.0`), before/after JSON kişisel verileri maskelenir | Sistem denetim izi korunur. |
| **`consent_records`** | Açık Rıza | **SAKLANIR (Silinmez)** | İspat yükümlülüğü (KVKK Md. 5/11) kapsamında kanıt olarak saklanır. |
| **`orders` (Snapshot)** | Mali Belge | **SAKLANIR (Snapshot)** | Fatura ve vergi mevzuatı (VUK/TTK) gereği sipariş anındaki alıcı adı, fatura adresi mali kayıt olarak kalır. *(Müşavir onayıyla)* |
| **`payments` / `payment_refunds`** | Finansal İşlem | **SAKLANIR** | MASAK ve bankacılık/iyzico mutabakat gereklilikleri doğrultusunda saklanır. |

---

## 5. Tüm Veritabanı Tablolarının Modül Modül Listesi (61 Tablo)

Aşağıda veritabanındaki 61 tablonun tamamı modül bazında özetlenmiştir:

### 5.1 Identity & Audit Modülü (9 Tablo)
- **`users`:** Kullanıcı kimlik tablosu (PK `id uuid`, `email`, `user_name`, `first_name`, `last_name`, `is_deleted`).
- **`roles`:** Rol tanımları (`Admin`, `Customer`).
- **`user_roles`:** Kullanıcı-rol çoktan-çoğa eşleme tablosu (`user_id`, `role_id`).
- **`user_claims`:** Kullanıcıya özel atanmış yetki claim'leri.
- **`role_claims`:** Role özel atanmış yetki claim'leri.
- **`user_logins`:** Harici oturum sağlayıcı kayıtları.
- **`user_tokens`:** Şifre sıfırlama, e-posta doğrulama token'ları.
- **`consent_records`:** KVKK / ETK açık rıza kayıtları ve IP damgaları.
- **`audit_logs`:** Veri değişiklik tarihçesi ve denetim izi logları.

### 5.2 Katalog & Envanter Modülü (14 Tablo)
- **`categories`:** Ürün kategorileri (ağaç yapısı, `parent_category_id`).
- **`category_translations`:** Kategori çoklu dil çevirileri (`locale`, `name`, `slug`).
- **`products`:** Ürün ana kartı (`product_type`, `base_price`, `currency`, `pre_order_enabled`).
- **`product_translations`:** Ürün çoklu dil çevirileri (`locale`, `name`, `slug` UK).
- **`product_variants`:** SKU ve seçenek varyantları (`option_name`, `option_value`, `price`).
- **`product_images`:** Ürün ve varyant medya galerisi (`storage_key`, `is_primary`).
- **`tags`:** Arama ve filtreleme etiketleri (`name`, `slug` UK).
- **`product_tags`:** Ürün-etiket çoka-çok eşleme tablosu.
- **`collections`:** Tematik koleksiyonlar (`slug` UK, `is_active`).
- **`collection_translations`:** Koleksiyon çevirileri (`locale`, `title`, `description`).
- **`collection_products`:** Koleksiyon-ürün eşleme tablosu.
- **`stock_items`:** Ürün/varyant stok sayacı (`quantity_on_hand`, `quantity_reserved`, `xmin`).
- **`stock_reservations`:** Aktif/süresi dolmuş sepet ve sipariş rezervasyonları (`is_exclusive`, `status`, `expires_at`).
- **`stock_movements`:** Stok defteri / hareket logları (`movement_type`, `quantity`).

### 5.3 Sipariş, Sepet ve Ödeme Modülü (8 Tablo)
- **`carts`:** Misafir veya üye sepet oturumu (`user_id`, `guest_id`, `expires_at`).
- **`cart_items`:** Sepet kalemleri (`product_id`, `variant_id`, `quantity`, `unit_price`).
- **`orders`:** Sipariş ana tablosu (`order_number` UK, `status`, `contact_email`, `contact_phone`, `total_amount`, `currency`).
- **`order_items`:** Sipariş snapshot kalemleri (`item_kind`, `product_id`, `gift_card_id`, snapshot alanları).
- **`order_status_histories`:** Sipariş durum geçiş tarihçesi.
- **`shipments`:** Kargo takip kayıtları (`carrier_name`, `tracking_number`, `status`).
- **`addresses`:** Kullanıcı kayıtlı adres defteri (`address_line1`, `city`, `district`).
- **`payments`:** Ödeme kayıtları (`conversation_id` UK, `iyzico_payment_id` UK, `amount`, `order_id` XOR `booking_id`).
- **`payment_events`:** iyzico callback/webhook payload logları.
- **`payment_refunds`:** İade işlemleri (`payment_id`, `amount`, `iyzico_refund_reference` UK, `status`).

### 5.4 Randevu ve Atölye (Bookings) Modülü (8 Tablo)
- **`locations`:** Fiziksel atölye mekânları/salonları (`name`, `address`, `city`).
- **`services`:** Atölye veya etkinlik hizmet türleri (`price`, `deposit_amount`, `payment_mode`, `default_capacity`).
- **`service_translations`:** Hizmet çoklu dil çevirileri (`locale`, `name`, `description`).
- **`availability_rules`:** Hizmetin haftalık standart çalışma saatleri (`day_of_week`, `start_time`, `end_time`).
- **`availability_exceptions`:** Özel tatil veya blokaj günleri (`exception_date`, `is_blocked`).
- **`sessions`:** Takvimdeki somut seanslar (`location_id`, `service_id`, `starts_at`, `ends_at`, `capacity`, `booked_count`). *`session_no_overlap` mekân kısıtlıdır.*
- **`bookings`:** Müşteri randevuları (`contact_name`, `contact_email`, `contact_phone`, snapshot fiyatlar, `party_size`, `status`, `expires_at`).

### 5.5 Hediye Çekleri & İndirim Modülü (4 Tablo)
- **`gift_cards`:** Hediye çeki kartı (`code_hash` UK, `last_four_chars`, `hmac_key_version`, `current_balance`, `status`).
- **`gift_card_transactions`:** Hediye çeki harcama ve bakiye hareket defteri (`balance_after`).
- **`discount_codes`:** Promosyon kodları (`code` UK, `upper(code)` index, `value`, `usage_count`, `max_usage_count`).
- **`discount_redemptions`:** İndirim kodu kullanım geçmişi.

### 5.6 Özel Sipariş Modülü (3 Tablo)
- **`custom_order_requests`:** Müşteri özel seramik sipariş talepleri (`reference_number` UK, `status`).
- **`custom_order_quotes`:** Atölye fiyat teklifleri (`amount`, `status`, `xmin`).
- **`custom_order_attachments`:** Müşteri referans çizim ve fotoğraf ekleri (`storage_key`).
- **`custom_order_status_histories`:** Özel sipariş süreç tarihçesi.

### 5.7 Yorumlar, Favoriler, Bildirimler ve İçerik (9 Tablo)
- **`reviews`:** Ürün yorumları (`rating`, `status`, UK `(user_id, product_id)`).
- **`review_images`:** Yorum kullanıcı fotoğrafları.
- **`favorites`:** Müşteri favori listesi (UK `(user_id, product_id)`).
- **`back_in_stock_subscriptions`:** Stok gelince haber ver abonelikleri.
- **`email_outboxes`:** E-posta gönderim kuyruğu (`sensitive_payload_protected`, `status`).
- **`pages`:** Statik sayfalar (`is_published`).
- **`page_translations`:** Sayfa çevirileri (`locale`, `slug`, `body_html`).
- **`blog_posts`:** Blog yazıları (`published_at`, `is_published`).
- **`blog_post_translations`:** Blog çevirileri (`locale`, `slug`, `content_html`).
- **`gallery_items`:** Atölye seramik galerisi fotoğrafları.
- **`gallery_item_translations`:** Galeri fotoğrafları alt metin çevirileri.
- **`site_settings`:** Dinamik site ayarları anahtar-değer tablosu (`key` UK).

---

## 6. Özet ve Sonuç

- **Tablo Sayısı:** Şemada toplam **61 tablo** bulunmaktadır.
- **Tam DDL SQL:** `docs/schema.sql` dosyası `dotnet ef migrations script` ile güncel şemadan birebir üretilmiştir.
- **Test Güvencesi:** 12 entegrasyon testinin tamamı başarıyla geçmektedir.
