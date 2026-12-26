# Toprak & Sır — Site İşleyişi, Hizmetler ve Alt Sayfa Rehberi

Bu doküman, **Toprak & Sır** el yapımı seramik e-ticaret, kişiye özel sipariş ve atölye randevu platformunun genel amacını, sunduğu hizmetleri, arka plan iş kurallarını ve sistemdeki tüm alt sayfaların çalışma mantığını ayrıntılı biçimde özetler.

---

## 1. Genel Amaç ve Teknoloji Mimarisi

- **Amaç**: El yapımı seramik ürünlerin (tekil *Unique* ve çok adetli *Multiple* parçalar) satışını, kişiye özel tasarım taleplerinin teklif-onay-ödeme sürecini, fiziksel atölye seans rezervasyonlarını, dijital hediye çeklerini ve mağaza/içerik yönetimini tek çatı altında güvenli şekilde yürütmek.
- **Backend**: ASP.NET Core 10 (Clean/Modular yapı: `Api`, `Application`, `Domain`, `Infrastructure`), Entity Framework Core + PostgreSQL (`xmin` iyimser eşzamanlılık + benzersiz kısıtlar), ASP.NET Core Identity çerez tabanlı kimlik doğrulama (JWT yok), FluentValidation, `IAppDbContext`.
- **Frontend**: Next.js 16 (App Router, `cacheComponents`, Turbopack), Tailwind CSS v4, `next-intl` (`tr` ve `en` çoklu dil), TanStack Query, React Hook Form + Zod.
- **Medya & Dosya**: Ürün ve içerik görselleri `IImageStorage` (`SkiaSharp`) ile EXIF/GPS verisi temizlenerek `400 / 800 / 1600 px` WebP varyantlarına dönüştürülür ve `/media/**` üzerinden sunulur. Özel sipariş ekleri ise herkese açık olmayan `IPrivateFileStorage` alanında saklanır ve yalnızca yetkili uçtan indirilir.

---

## 2. Sağlanan Ana Hizmetler ve İş Kuralları

1. **Hazır & Tekil Seramik Satışı**:
   - **Tekil (Unique) ürünler**: Stok `1` adettir; aynı anda yalnızca tek aktif sepet rezervasyonuna veritabanı kısıtıyla izin verilir.
   - **Çok adetli (Multiple) & Ön Sipariş**: Varyasyon (renk/boyut/SKU) bazlı stok tutulur; stok sıfırlandığında ön sipariş açıksa tahmini üretim süresi gösterilir, kapalıysa "Stoğa gelince haber ver" aboneliği sunulur.
   - **Sunucu Tarafı Hesaplama**: Fiyat, kargo ücreti, ücretsiz kargo eşiği, indirim kodu ve hediye çeki düşümü her zaman sunucuda hesaplanır; para birimi `TRY` (`decimal`) cinsindendir.
2. **Kişiye Özel Sipariş (Teklif Akışı)**:
   - Müşteri açıklama, bütçe aralığı, hedef tarih ve referans görsellerle talep oluşturur.
   - Atölye admin/personeli talebi inceler, fiyat + süre + geçerlilik tarihi içeren teklif hazırlar (`PendingQuote → Quoted → Accepted → Paid → InProduction → Completed` durum makinesi).
   - Süresi dolan teklifler `CustomOrderQuoteExpirationBackgroundService` tarafından otomatik düşürülür.
3. **Atölye & Seans Rezervasyonu**:
   - Mekânlar, hizmetler, haftalık müsaitlik kuralları ve istisna/tatil günleri üzerinden ileri tarihli seanslar üretilir.
   - Ödeme modu `Full` (tam ücret), `Deposit` (kapora) veya `None` (ücretsiz/yerinde) olabilir; onay gerektiren hizmetler `PendingApproval` olarak başlar.
   - Onaylanan randevular için `.ics` takvim dosyası ve e-posta bildirimi üretilir.
4. **Dijital Hediye Çeki ve İndirim Kodları**:
   - Hediye çekleri HMAC-SHA256 özet (`CodeHash`) ile saklanır; ödeme doğrulandığında aktifleştirilip alıcı e-postasına HTML-escape edilmiş güvenli kod olarak gönderilir.
- **Ödeme & İptal Sistemi (iyzico)**:
   - Kart bilgisi asla sunucuda tutulmaz. Ödeme doğrulama `HandleIyzicoCallbackAsync` içinde tutar/para birimi/`ConversationId` kontrolü ve atomik `ExecuteUpdateAsync` ile idempotent yapılır.
   - El yapımı seramik ürünlerde iade yoktur; yalnızca kargoya verilmeden önce veya atölye seansı iptalinde oluşan ücret iadeleri Admin tarafından `IPaymentGateway.RefundAsync` üzerinden işlenir.

---

## 3. Vitrin ve Mağaza Alt Sayfaları (`/[locale]/...`)

### `/` — Ana Sayfa (`app/[locale]/page.tsx`)
- **İşlevi**: Markanın vitrin girişi.
- **Bölümler**: Üst duyuru şeridi ve gezinme çubuğu (`SiteHeader`), stüdyo hero fotoğrafı (`hero-ceramic.jpg`), veritabanından çekilen öne çıkan 4 ürün kartı, 3 ana hizmet kartı (Özel Sipariş, Atölye, Hediye Çeki), 4 maddelik atölye güvence şeridi (`1240°C Taş Seramik`, `El İşçiliği`, `Kırılma Garantili Kargo`, `Moda Atölye Deneyimi`) ve galeri önizleme şeridi.

### `/urunler` — Ürün Kataloğu (`(shop)/urunler/page.tsx`)
- **İşlevi**: Aktif ürünlerin filtrelenmesi, aranması ve sıralanması.
- **Özellikler**: Ad/açıklama metin araması (`search`), min/max fiyat aralığı (`minPrice`, `maxPrice`), "Sadece stoktakiler" (`inStockOnly`), kategori filtreleri, sıralama (`Önerilen`, `En Yeni`, `Fiyat Artan`, `Fiyat Azalan`) ve sayfalama.

### `/urunler/[slug]` — Ürün Detay Sayfası (`(shop)/urunler/[slug]/page.tsx`)
- **İşlevi**: Tek bir ürünün tüm detaylarını, satın alma kontrollerini ve sosyal kanıtları sunar.
- **Bölümler**:
  - Yakınlaştırmalı çoklu ürün galerisi (`ProductGallery`).
  - Varyasyon seçimi, anlık stok/ön sipariş rozeti, favori kalp butonu ve sepetteyse **satır içi adet `+` / `−` / `Sepetten çıkar` kontrol çubuğu** (`ProductPurchasePanel`), 1,5 sn'de yavaşça solan bildirimler.
  - Stok yoksa "Stoğa gelince haber ver" e-posta abonelik formu (`BackInStockController`).
  - Onaylı müşteri yorumları ve giriş yapmış kullanıcılar için yıldız/yorum gönderme alanı (`ProductReviewsSection`; kullanıcı başına 1 yorum sınırı + rate limit).
  - Trendyol tarzı **"Benzer Ürünler"** ve **"Bunu Alanlar Şunları da Sepetine Ekledi"** öneri blokları (`ProductRecommendations`).
  - SEO için `Product` JSON-LD yapısal verisi ve `hreflang` etiketleri.

### `/sepet` — Alışveriş Sepeti (`(shop)/sepet/page.tsx`)
- **İşlevi**: Misafir (`guest_token` HttpOnly çerezi) ve giriş yapmış kullanıcı sepet yönetimi.
- **İşlemler**: Adet artırma/azaltma, ürün çıkarma, stok rezervasyon süresi geri sayımı, ücretsiz kargo eşiği ilerleme göstergesi, fiyat değişikliği uyarısı ve `/odeme` sayfasına geçiş.

### `/odeme` — Sipariş ve Ödeme Tamamlama (`(shop)/odeme/page.tsx`)
- **İşlevi**: Sepetin siparişe dönüştürülmesi (`POST /api/v1/checkout`) ve iyzico ödeme formunun başlatılması (`POST /api/v1/payments/iyzico/initialize`).
- **İşlemler**: Kayıtlı adres seçimi veya yeni teslimat/fatura adresi girişi, hediye paketi ve hediye notu, indirim kodu (`ValidateDiscount`) ve hediye çeki kodu uygulama, Mesafeli Satış ve Ön Bilgilendirme onay kutuları.

### `/siparis/[orderNumber]` — Sipariş Sonuç & Detay (`(shop)/siparis/[orderNumber]/page.tsx`)
- **İşlevi**: Ödeme sonrası veya hesap üzerinden sipariş özeti görüntüleme; bekleyen ödemeyi iptal etme veya ödemeyi yeniden başlatma. Misafir siparişlerde e-posta doğrulaması istenir.

### `/ozel-siparis` — Kişiye Özel Sipariş Talebi (`(shop)/ozel-siparis/page.tsx`)
- **İşlevi**: Giriş yapmış müşterilerin özel seramik tasarımı talep etmesi (`CustomOrdersController`).
- **İşlemler**: Açıklama, hedef teslim tarihi, minimum/maksimum bütçe ve çoklu referans görsel yükleme (rate limit'li).

### `/atolye` ve `/atolye/[slug]` — Atölye Hizmetleri & Seans Seçimi (`(shop)/atolye/...`)
- **İşlevi**: Atölye deneyimlerini listeler (`/atolye`), seçilen hizmetin açıklamasını, kapasitesini, iptal kuralını ve uygun tarih/saat seanslarını gösterir (`/atolye/[slug]`).
- **İşlemler**: Müsait seans seçimi, katılımcı sayısı, iletişim bilgileri ile rezervasyon oluşturma (`POST /api/v1/bookings`) ve gerekiyorsa iyzico ödemesine yönlendirme.

### `/randevu` ve `/randevu/[referans]` — Randevu Sorgulama & Sonuç (`(shop)/randevu/...`)
- **İşlevi**: Referans kodu (ve misafir için e-posta) ile randevu durumu görüntüleme, `.ics` takvim dosyası indirme ve iptal süresi içindeyse randevuyu iptal etme.

### `/hediye-ceki` — Hediye Çeki Satın Alma & Bakiye Sorgulama (`(shop)/hediye-ceki/page.tsx`)
- **İşlevi**: Hazır tutarlar (`250–2500 TRY`) veya özel tutarla dijital hediye çeki siparişi verme (TR telefon formatlı doğrulama) ve mevcut çek kodunun bakiyesini/son kullanma tarihini sorgulama.

### `/blog`, `/blog/[slug]`, `/galeri`, `/hakkimizda`, `/sss`, `/kvkk`, `/mesafeli-satis`, `/iade`
- **İşlevi**: Admin panelinden yönetilen ve sunucuda XSS'e karşı sanitize edilmiş Markdown ile render edilen vitrin içerik ve yasal bilgilendirme sayfaları (`ContentController`).

### Özel 404 Sayfası (`app/[locale]/not-found.tsx`)
- **İşlevi**: Bulunamayan ürün veya hatalı URL'lerde marka tasarımına uygun yönlendirme ekranı sunar.

---

## 4. Kimlik Doğrulama ve Müşteri Hesabı Alt Sayfaları (`/[locale]/(account)/...`)

- **`/giris`**: E-posta/parola ile giriş, şifre göster/gizle düğmesi, 2FA aktifse TOTP/kurtarma kodu doğrulama adımı, kilitleme (lockout) ve rate-limit koruması.
- **`/kayit`**: Yeni müşteri kaydı (TR karakterli güçlü parola kuralları, ad/soyad, e-posta doğrulama kodu gönderimi).
- **`/eposta-onay`**: Kayıt sonrası e-postaya gelen doğrulama bağlantısı/kodu ile hesabı aktifleştirme.
- **`/sifremi-unuttum` ve `/sifre-sifirla`**: E-posta üzerinden güvenli parola sıfırlama talebi ve yeni parola belirleme.
- **`/hesabim`**: `AccountShell` düzeni içinde profil özeti, mevcut/yeni şifre değiştirme, **2FA TOTP QR kod kurulumu & kurtarma kodları** (`qrcode`) ve **KVKK Hesap Silme/Anonimleştirme** işlemi.
- **`/siparislerim`**: Müşterinin tüm siparişleri, Türkçe durum rozetleri ve sipariş detayına geçiş (`OrdersClient`). Ürünlerde iade talebi akışı bulunmaz.
- **`/adreslerim`**: Kayıtlı teslimat/fatura adreslerini listeleme, yeni adres ekleme, varsayılan yapma ve silme.
- **`/favoriler`**: Favori ürün kartları, **Sepete Ekle** butonu, çöp kutusu ikonlu kaldırma butonu ve 1,5 sn'de solan bildirim.
- **`/hesabim/randevularim` ve `/randevularim`**: Kullanıcının atölye rezervasyonları, durumları, `.ics` indirme ve iptal işlemleri.
- **`/hesabim/ozel-siparisler`**: Özel sipariş taleplerinin durumu, gelen teklifleri görüntüleme, **Teklifi Kabul Et / Reddet** ve kabul sonrası ödeme başlatma.

---

## 5. Yönetim Paneli Alt Sayfaları (`/[locale]/admin/...`)

Admin paneli arama motorlarına kapalıdır (`noindex, nofollow`). `Admin` ve `Staff` rolleri girebilir; **2FA zorunludur** (`AdminTwoFactorRequirementFilter` + `AdminLayout` `<Suspense>` oturum kapısı). Para iadesi, kullanıcı/rol yönetimi ve site ayarları yalnızca `Admin` rolüne açıktır. Tüm yazma işlemleri maskelenmiş kişisel verilerle `AuditLog`'a kaydedilir.

- **`/admin` — Kontrol Paneli**: Bugünkü/haftalık sipariş sayısı ve cirosu, bekleyen ödemeler, onay bekleyen yorum/özel sipariş/randevu sayıları, düşük stok uyarıları ve yaklaşan 7 günün seansları.
- **`/admin/403`**: Yetkisiz erişim (ör. `Customer` rolü) bilgilendirme ekranı.
- **`/admin/urunler`, `/admin/urunler/yeni`, `/admin/urunler/[id]`**: Sunucu tarafı arama/filtre/sıralama/sayfalamalı ürün listesi; TR/EN sekmeli ürün oluşturma/düzenleme, `Unique`/`Multiple` tür, ön sipariş süresi, kategori/koleksiyon/etiket, varyasyon (SKU, fiyat, aktiflik), çoklu görsel yükleme (sıralama, ana görsel, TR/EN alt metin) ve onaylı soft-delete.
- **`/admin/stok`**: Ürün ve varyasyon bazında mevcut/rezerve stok görünümü; zorunlu açıklama ile stok girişi ve düzeltme (`StockMovement` kaydı).
- **`/admin/kategoriler` ve `/admin/koleksiyonlar`**: TR/EN çok dilli kategori ve koleksiyon ekleme, düzenleme, sıralama ve silme.
- **`/admin/indirimler`**: Yüzdesel veya sabit tutarlı indirim kuponları, tarih aralığı, minimum sepet tutarı ve maksimum kullanım limiti yönetimi.
- **`/admin/siparisler` ve `/admin/siparisler/[id]`**: Durum/tarih/arama filtreli sipariş listesi; detayda kalemler, adres, ödeme, durum geçmişi, durum geçişi (`Processing → InProduction → Shipped → Delivered` veya iptal), kargo takip no girişi (kargoya verilince müşteriye e-posta) ve iç not ekleme.
- **`/admin/iadeler`** *(Yalnızca Admin)*: Müşteri talebi veya sipariş/randevu iptalinden doğan `Requested` iade kayıtlarını inceleme; onaylandığında `IPaymentGateway.RefundAsync` ile idempotent iade ve müşteriye e-posta.
- **`/admin/odemeler`**: Tüm ödeme işlemlerinin iyzico referansları, tutar ve durumlarının salt okunur listesi; `Admin` için ham `PaymentEvent` kayıtları.
- **`/admin/ozel-siparisler` ve `/admin/ozel-siparisler/[id]`**: Özel sipariş talepleri listesi, yetkili ek indirme/görüntüleme, fiyat/süre/geçerlilik içeren teklif oluşturma veya revize etme, durum makinesi geçişleri ve iç not.
- **`/admin/randevular`**: Tarih/durum/hizmet filtreli randevu listesi; `PendingApproval` onay/red, `NoShow`, `Completed`, admin iptali ve iç not.
- **`/admin/seanslar`**: Ay/hafta seans takvimi, seans doluluk ve katılımcı listesi, tek seferlik özel seans ekleme ve seans iptali (bağlı randevuları iptal edip müşteriye e-posta ve ödenmişse iade talebi açar).
- **`/admin/hizmetler` ve `/admin/mekanlar`**: Atölye hizmetleri (ödeme modu `Full`/`Deposit`/`None`, kapora, kapasite, süre, iptal saati) ve mekân CRUD'ları; haftalık müsaitlik kuralları, istisna günleri ve **"Seansları Yeniden Üret"** işlemi.
- **`/admin/yorumlar`**: Onay bekleyen müşteri yorumları kuyruğu; neden belirterek reddetme, onaylama ve silme (yalnızca `Approved` yorumlar vitrine çıkar).
- **`/admin/icerik`**: Sayfalar (`hakkimizda`, `sss`, `kvkk`, `mesafeli-satis`, `iade`), blog yazıları ve galeri öğeleri için güvenli Markdown editörü (sunucuda `MarkdownSanitizer` ile sanitize edilir) ve görsel yönetimi.
- **`/admin/kullanicilar`** *(Yalnızca Admin)*: Kullanıcı arama/listeleme, rol atama (`Admin`/`Staff`/`Customer` — kendi admin rolünü kaldırma korumalı), hesap kilitleme/açma ve parola doğrulamalı KVKK anonimleştirme.
- **`/admin/denetim`**: Aktör, varlık ve tarih filtreli salt okunur `AuditLog` inceleme ekranı.
- **`/admin/ayarlar`** *(Yalnızca Admin)*: `SiteSetting` düzenleme (rezervasyon süresi, sabit kargo ücreti, ücretsiz kargo eşiği, seans üretim gün sayısı, bildirim e-postası vb.).
- **`/admin/raporlar`**: Tarih aralığına göre satış cirosu, en çok satan ürünler, ödeme dağılımı, randevu doluluk oranı ve formül enjeksiyonuna (`=,+,-,@`) karşı temizlenmiş CSV dışa aktarma.

---

## 6. Güvenlik, Arka Plan Servisleri ve SEO Özeti

- **Güvenlik Katmanları**:
  - Çift gönderimli `Antiforgery` (`XSRF-TOKEN` + `X-XSRF-TOKEN`), `SecurityHeadersMiddleware`, `next.config.ts` üzerinde zorunlu CSP (`frame-ancestors 'none'`).
  - `Program.cs` içinde `UseForwardedHeaders()` ve üç ayrı rate-limit politikası: `auth` (10/dk), `commerce` (30/dk — sepet, checkout, randevu, özel sipariş, hediye çeki satın alma, favori, iade talebi) ve `reviews` (5/dk + kullanıcı/ürün başına tek yorum).
  - `/health` uç noktası PostgreSQL bağlantısını (`DatabaseHealthCheck`) canlı doğrular.
- **Arka Plan Servisleri (`IHostedService`)**:
  - `EmailOutboxBackgroundService`: Kuyruktaki e-postaları güvenli şekilde gönderir (`FileEmailSender` veya `SmtpEmailSender`).
  - `ReservationCleanupBackgroundService`: Süresi dolan sepet/sipariş stok rezervasyonlarını serbest bırakır.
  - `PaymentReconciliationBackgroundService`: Askıda kalan ödemeleri uzlaştırır.
  - `BookingBackgroundServices`: Ödeme süresi dolan randevu hold'larını düşürür ve yaklaşan seans hatırlatmalarını üretir.
  - `CustomOrderQuoteExpirationBackgroundService`: Geçerlilik süresi dolan özel sipariş tekliflerini sonlandırır.
- **SEO**: `frontend/src/app/robots.ts` (`/admin` ve hesap sayfalarını gizler), `frontend/src/app/sitemap.ts` (ürün, kategori, blog ve atölye URL'lerini dinamik üretir), sayfa bazlı `generateMetadata` + `hreflang` (`tr`/`en`) + `Product` JSON-LD.
