using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Seramik.Application.Common.Interfaces;
using Seramik.Domain.Modules.Audit;
using Seramik.Domain.Modules.Bookings;
using Seramik.Domain.Modules.Catalog;
using Seramik.Domain.Modules.Content;
using Seramik.Domain.Modules.Inventory;
using Seramik.Infrastructure.Identity;

namespace Seramik.Infrastructure.Persistence.Seed;

public static class DataSeeder
{
    private static readonly SemaphoreSlim SeedLock = new(1, 1);

    public static async Task SeedAsync(IServiceProvider serviceProvider)
    {
        await SeedLock.WaitAsync();
        try
        {
            await SeedCoreAsync(serviceProvider);
        }
        finally
        {
            SeedLock.Release();
        }
    }

    private static async Task SeedCoreAsync(IServiceProvider serviceProvider)
    {
        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<ApplicationRole>>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var configuration = scope.ServiceProvider.GetRequiredService<IConfiguration>();
        var logger = scope.ServiceProvider.GetRequiredService<ILogger<AppDbContext>>();

        // 1. Rolleri oluştur (Admin, Staff, Customer)
        string[] roles = ["Admin", "Staff", "Customer"];
        foreach (var role in roles)
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                await roleManager.CreateAsync(new ApplicationRole(role));
            }
        }

        // 2. Admin kullanıcısı: SADECE user-secrets / environment'tan okunur, şifre asla koda yazılmaz!
        var adminEmail = configuration["Seed:AdminEmail"];
        var adminPassword = configuration["Seed:AdminPassword"];

        if (!string.IsNullOrWhiteSpace(adminEmail) && !string.IsNullOrWhiteSpace(adminPassword))
        {
            var existingAdmin = await userManager.FindByEmailAsync(adminEmail);
            if (existingAdmin is null)
            {
                var adminUser = new ApplicationUser
                {
                    UserName = adminEmail,
                    Email = adminEmail,
                    FirstName = "Sistem",
                    LastName = "Yöneticisi",
                    EmailConfirmed = true
                };

                var createResult = await userManager.CreateAsync(adminUser, adminPassword);
                if (createResult.Succeeded)
                {
                    await userManager.AddToRoleAsync(adminUser, "Admin");
                    logger.LogInformation("Admin kullanıcısı seed edildi: {Email}", adminEmail);
                }
                else
                {
                    logger.LogWarning("Admin kullanıcısı oluşturulamadı: {Errors}",
                        string.Join(", ", createResult.Errors.Select(e => e.Description)));
                }
            }
        }

        // 3. Örnek Kategoriler ve Ürünler
        if (!await context.Categories.IgnoreQueryFilters().AnyAsync())
        {
            var catVazolar = new Category
            {
                SortOrder = 1,
                IsActive = true,
                Translations =
                {
                    new CategoryTranslation
                    {
                        Locale = "tr",
                        Name = "Vazolar",
                        Slug = "vazolar",
                        Description = "El yapımı özel tasarım seramik vazolar."
                    },
                    new CategoryTranslation
                    {
                        Locale = "en",
                        Name = "Vases",
                        Slug = "vases",
                        Description = "Handmade bespoke ceramic vases."
                    }
                }
            };

            var catTabaklar = new Category
            {
                SortOrder = 2,
                IsActive = true,
                Translations =
                {
                    new CategoryTranslation
                    {
                        Locale = "tr",
                        Name = "Tabak & Kupa",
                        Slug = "tabak-kupa",
                        Description = "Sofranıza zarafet katacak el yapımı tabaklar ve kupalar."
                    },
                    new CategoryTranslation
                    {
                        Locale = "en",
                        Name = "Tableware & Mugs",
                        Slug = "tableware-mugs",
                        Description = "Handmade plates and mugs to elevate your dining."
                    }
                }
            };

            context.Categories.AddRange(catVazolar, catTabaklar);
            await context.SaveChangesAsync();

            // Ürün 1: Tekil el yapımı vazo (Unique - 1 adet)
            var p1 = new Product
            {
                CategoryId = catVazolar.Id,
                ProductType = ProductType.Unique,
                BasePrice = 1250.00m,
                Currency = "TRY",
                IsActive = true,
                SortOrder = 1,
                Translations =
                {
                    new ProductTranslation
                    {
                        Locale = "tr",
                        Name = "Kobalt Mavi Seramik Vazo",
                        Slug = "kobalt-mavi-seramik-vazo",
                        Description = "Tek adet üretilmiş, özel sır tekniğiyle kobalt mavisi tonlarında el yapımı vazo."
                    },
                    new ProductTranslation
                    {
                        Locale = "en",
                        Name = "Cobalt Blue Ceramic Vase",
                        Slug = "cobalt-blue-ceramic-vase",
                        Description = "One-of-a-kind handmade vase in cobalt blue glazes."
                    }
                }
            };

            // Ürün 2: Çok adetli kupa (Multiple)
            var p2 = new Product
            {
                CategoryId = catTabaklar.Id,
                ProductType = ProductType.Multiple,
                BasePrice = 350.00m,
                Currency = "TRY",
                IsActive = true,
                SortOrder = 2,
                Translations =
                {
                    new ProductTranslation
                    {
                        Locale = "tr",
                        Name = "Toprak Dokulu Seramik Kupa",
                        Slug = "toprak-dokulu-seramik-kupa",
                        Description = "Rustik dokulu, taş seramikten üretilmiş günlük kahve kupası."
                    },
                    new ProductTranslation
                    {
                        Locale = "en",
                        Name = "Earthy Textured Ceramic Mug",
                        Slug = "earthy-textured-ceramic-mug",
                        Description = "Handmade stoneware coffee mug with rustic earthy texture."
                    }
                }
            };

            context.Products.AddRange(p1, p2);
            await context.SaveChangesAsync();

            // Stok Kayıtları
            context.StockItems.AddRange(
                new StockItem
                {
                    ProductId = p1.Id,
                    QuantityOnHand = 1,
                    QuantityReserved = 0
                },
                new StockItem
                {
                    ProductId = p2.Id,
                    QuantityOnHand = 25,
                    QuantityReserved = 0
                }
            );
            await context.SaveChangesAsync();
        }

        // 4. Örnek Mekân ve Hizmet
        if (!await context.Locations.AnyAsync())
        {
            var location = new Location
            {
                Name = "Moda Seramik Atölyesi",
                Address = "Caferağa Mah. Moda Cad. No: 42",
                City = "İstanbul",
                IsActive = true
            };
            context.Locations.Add(location);
            await context.SaveChangesAsync();

            var service = new Service
            {
                LocationId = location.Id,
                PaymentMode = BookingPaymentMode.Full,
                Price = 1500.00m,
                Currency = "TRY",
                DurationMinutes = 120,
                DefaultCapacity = 6,
                CancellationHours = 48,
                RequiresApproval = false,
                IsActive = true,
                SortOrder = 1,
                Translations =
                {
                    new ServiceTranslation
                    {
                        Locale = "tr",
                        Name = "Çömlekçi Çarkı Deneyim Atölyesi",
                        Slug = "comlekci-carki-deneyim-atolyesi",
                        Description = "2 saatlik temel çark eğitimi ve kendi formunuzu şekillendirme deneyimi."
                    },
                    new ServiceTranslation
                    {
                        Locale = "en",
                        Name = "Pottery Wheel Workshop Experience",
                        Slug = "pottery-wheel-workshop-experience",
                        Description = "2-hour beginner pottery wheel throwing workshop."
                    }
                },
                AvailabilityRules =
                {
                    new AvailabilityRule
                    {
                        DayOfWeek = DayOfWeek.Saturday,
                        StartTime = new TimeOnly(14, 0),
                        EndTime = new TimeOnly(16, 0),
                        IsActive = true
                    },
                    new AvailabilityRule
                    {
                        DayOfWeek = DayOfWeek.Wednesday,
                        StartTime = new TimeOnly(18, 0),
                        EndTime = new TimeOnly(20, 0),
                        IsActive = true
                    }
                }
            };
            context.Services.Add(service);
            await context.SaveChangesAsync();
        }

        // 5. Varsayılan Site Ayarları
        var defaultAdminNotifyEmail = !string.IsNullOrWhiteSpace(adminEmail)
            ? adminEmail
            : "atolye@topraksir.local";

        var defaultSettings = new (string Key, string Value, string Desc)[]
        {
            ("ReservationTimeoutMinutes", "15", "Sepet stok rezervasyon süresi (dakika)"),
            ("PaymentWindowMinutes", "30", "Ödeme başlatıldığında uzatılan rezervasyon penceresi (dakika)"),
            ("ShippingFlatRate", "85.00", "Sabit kargo ücreti (TRY)"),
            ("FreeShippingThreshold", "1500.00", "Ücretsiz kargo eşiği (TRY)"),
            ("LegalDocumentVersion", "2026.1", "Mesafeli satış ve ön bilgilendirme belge sürümü"),
            ("AdminNotificationEmail", defaultAdminNotifyEmail, "Yeni özel sipariş taleplerinin bildirileceği yönetici e-postası"),
            ("SessionGenerationDays", "60", "Otomatik seans üretimi için ileri gün sayısı"),
            ("BookingPaymentTimeoutMinutes", "15", "Ödeme bekleyen randevu hold süresi (dakika)")
        };

        foreach (var (key, value, desc) in defaultSettings)
        {
            if (!await context.SiteSettings.AnyAsync(s => s.Key == key))
            {
                context.SiteSettings.Add(new SiteSetting
                {
                    Key = key,
                    Value = value,
                    Description = desc
                });
            }
        }
        await context.SaveChangesAsync();

        // 6. Gerçekçi Vitrin Görselleri, Ek Ürünler, Koleksiyonlar, Seanslar ve CMS İçerikleri
        await SeedRealisticStorefrontDataAsync(context, scope.ServiceProvider.GetRequiredService<IImageStorage>());
    }

    private static async Task<string?> TryUploadSeedAssetAsync(IImageStorage imageStorage, string fileName)
    {
        var candidates = new[]
        {
            Path.Combine(AppContext.BaseDirectory, "Persistence", "Seed", "Assets", fileName),
            Path.Combine(Directory.GetCurrentDirectory(), "Persistence", "Seed", "Assets", fileName),
            Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), "..", "Seramik.Infrastructure", "Persistence", "Seed", "Assets", fileName))
        };

        var filePath = candidates.FirstOrDefault(File.Exists);
        if (filePath is null) return null;

        await using var stream = File.OpenRead(filePath);
        var uploaded = await imageStorage.UploadAsync(stream, fileName);
        return uploaded.StorageKey;
    }

    private static async Task SeedRealisticStorefrontDataAsync(AppDbContext context, IImageStorage imageStorage)
    {
        // 6a. Mevcut ilk 2 ürüne görsel yoksa ekle
        var existingImgMap = new (string Slug, string FileName, string AltTr, string AltEn)[]
        {
            ("kobalt-mavi-seramik-vazo", "vase-cobalt.jpg", "Kobalt Mavi Seramik Vazo", "Cobalt Blue Ceramic Vase"),
            ("toprak-dokulu-seramik-kupa", "mug-earthy.jpg", "Toprak Dokulu Seramik Kupa", "Earthy Textured Ceramic Mug")
        };

        foreach (var (slug, fileName, altTr, altEn) in existingImgMap)
        {
            var prod = await context.Products
                .Include(p => p.Images)
                .FirstOrDefaultAsync(p => p.Translations.Any(t => t.Slug == slug));
            if (prod is not null && prod.Images.Count == 0)
            {
                var key = await TryUploadSeedAssetAsync(imageStorage, fileName);
                if (key is not null)
                {
                    context.ProductImages.Add(new ProductImage
                    {
                        ProductId = prod.Id,
                        StorageKey = key,
                        Width = 800,
                        Height = 1000,
                        AltTextTr = altTr,
                        AltTextEn = altEn,
                        SortOrder = 1,
                        IsPrimary = true
                    });
                }
            }
        }
        await context.SaveChangesAsync();

        // 6b. Ek Kategoriler & 4 Yeni Gerçekçi Ürün
        if (!await context.Products.IgnoreQueryFilters().AnyAsync(p => p.Translations.Any(t => t.Slug == "deniz-yesili-yemek-tabagi-seti")))
        {
            var catKaseler = new Category
            {
                SortOrder = 3,
                IsActive = true,
                Translations =
                {
                    new CategoryTranslation { Locale = "tr", Name = "Kaseler & Servis", Slug = "kaseler-servis", Description = "Sofraya sıcaklık katan el yapımı servis kaseleri ve demlikler." },
                    new CategoryTranslation { Locale = "en", Name = "Bowls & Serving", Slug = "bowls-serving", Description = "Handmade serving bowls and teapots for warm gatherings." }
                }
            };
            var catDekor = new Category
            {
                SortOrder = 4,
                IsActive = true,
                Translations =
                {
                    new CategoryTranslation { Locale = "tr", Name = "Dekoratif Objeler", Slug = "dekoratif-objeler", Description = "Yaşam alanları için şamdan, tütsülük ve heykelsi parçalar." },
                    new CategoryTranslation { Locale = "en", Name = "Decorative Objects", Slug = "decorative-objects", Description = "Candle holders, incense dishes, and sculptural accents." }
                }
            };
            context.Categories.AddRange(catKaseler, catDekor);
            await context.SaveChangesAsync();

            var catTabak = await context.Categories.FirstOrDefaultAsync(c => c.Translations.Any(t => t.Slug == "tabak-kupa")) ?? catKaseler;

            var extraProducts = new[]
            {
                (
                    CatId: catTabak.Id,
                    Type: ProductType.Multiple,
                    Price: 1680.00m,
                    Stock: 12,
                    Sort: 3,
                    File: "plate-set.jpg",
                    SlugTr: "deniz-yesili-yemek-tabagi-seti",
                    NameTr: "Deniz Yeşili 4'lü Yemek Tabağı Seti",
                    DescTr: "1240°C'de yüksek dereceli taş seramikten üretilmiş, mat adaçayı ve benekli krem sırlı 4 parçalı el yapımı yemek tabağı seti. Bulaşık makinesinde yıkanabilir.",
                    SlugEn: "sage-stoneware-dinner-plate-set",
                    NameEn: "Sage Stoneware Dinner Plate Set (4 pcs)",
                    DescEn: "Set of 4 wheel-thrown stoneware dinner plates finished in matte sage and speckled cream glazes. Dishwasher safe."
                ),
                (
                    CatId: catKaseler.Id,
                    Type: ProductType.Multiple,
                    Price: 740.00m,
                    Stock: 18,
                    Sort: 4,
                    File: "bowl-terracotta.jpg",
                    SlugTr: "terrakota-adacayi-servis-kasesi",
                    NameTr: "Terrakota & Adaçayı Servis Kasesi",
                    DescTr: "Dış yüzeyi ham terrakota dokusunu koruyan, iç yüzeyi saten adaçayı sırlı geniş salata ve meyve servis kasesi (26 cm).",
                    SlugEn: "terracotta-sage-serving-bowl",
                    NameEn: "Terracotta & Sage Serving Bowl",
                    DescEn: "Generous 26 cm serving bowl featuring raw terracotta exterior and satin sage glazed interior."
                ),
                (
                    CatId: catKaseler.Id,
                    Type: ProductType.Multiple,
                    Price: 1390.00m,
                    Stock: 8,
                    Sort: 5,
                    File: "teapot-ceramic.jpg",
                    SlugTr: "bambu-sapli-tas-seramik-demlik",
                    NameTr: "Bambu Saplı Taş Seramik Demlik",
                    DescTr: "Kum beji benekli sırlı gövdeye ve el işçiliği doğal bambu sapa sahip 750 ml kapasiteli demlik. İç süzgeç delikleri el ile açılmıştır.",
                    SlugEn: "bamboo-handle-stoneware-teapot",
                    NameEn: "Bamboo Handle Stoneware Teapot",
                    DescEn: "750 ml hand-thrown stoneware teapot with speckled sand glaze and natural arched bamboo handle."
                ),
                (
                    CatId: catDekor.Id,
                    Type: ProductType.Multiple,
                    Price: 520.00m,
                    Stock: 20,
                    Sort: 6,
                    File: "candle-holder.jpg",
                    SlugTr: "minimalist-seramik-samdan-tutsuluk",
                    NameTr: "Minimalist Seramik Şamdan & Tütsülük",
                    DescTr: "Ham kil kenarlı mat fildişi sırlı sütun mumluk ve uyumlu tütsülük tabağı ikili seti.",
                    SlugEn: "minimalist-ceramic-candle-incense-set",
                    NameEn: "Minimalist Ceramic Candle & Incense Set",
                    DescEn: "Hand-thrown pillar candle holder and matching incense dish in warm matte ivory glaze."
                )
            };

            foreach (var item in extraProducts)
            {
                var prod = new Product
                {
                    CategoryId = item.CatId,
                    ProductType = item.Type,
                    BasePrice = item.Price,
                    Currency = "TRY",
                    IsActive = true,
                    SortOrder = item.Sort,
                    Translations =
                    {
                        new ProductTranslation { Locale = "tr", Name = item.NameTr, Slug = item.SlugTr, Description = item.DescTr },
                        new ProductTranslation { Locale = "en", Name = item.NameEn, Slug = item.SlugEn, Description = item.DescEn }
                    }
                };
                context.Products.Add(prod);
                await context.SaveChangesAsync();

                context.StockItems.Add(new StockItem { ProductId = prod.Id, QuantityOnHand = item.Stock, QuantityReserved = 0 });

                var key = await TryUploadSeedAssetAsync(imageStorage, item.File);
                if (key is not null)
                {
                    context.ProductImages.Add(new ProductImage
                    {
                        ProductId = prod.Id,
                        StorageKey = key,
                        Width = 800,
                        Height = 1000,
                        AltTextTr = item.NameTr,
                        AltTextEn = item.NameEn,
                        SortOrder = 1,
                        IsPrimary = true
                    });
                }
            }
            await context.SaveChangesAsync();
        }

        // 6c. Koleksiyonlar
        if (!await context.Collections.AnyAsync())
        {
            var col1 = new Collection
            {
                Slug = "toprak-sir-imza",
                SortOrder = 1,
                IsActive = true,
                Translations =
                {
                    new CollectionTranslation { Locale = "tr", Name = "Toprak & Sır İmza Koleksiyonu", Description = "Atölyemizin özgün sır reçeteleriyle hazırlanan sınırlı seri parçalar." },
                    new CollectionTranslation { Locale = "en", Name = "Toprak & Sır Signature Collection", Description = "Limited pieces crafted with our studio's signature glaze recipes." }
                }
            };
            var col2 = new Collection
            {
                Slug = "gunluk-sofra-serisi",
                SortOrder = 2,
                IsActive = true,
                Translations =
                {
                    new CollectionTranslation { Locale = "tr", Name = "Günlük Sofra Serisi", Description = "Her gün kullanıma uygun dayanıklı taş seramik sofra ürünleri." },
                    new CollectionTranslation { Locale = "en", Name = "Everyday Tableware", Description = "Durable stoneware pieces designed for daily rituals." }
                }
            };
            context.Collections.AddRange(col1, col2);
            await context.SaveChangesAsync();
        }

        // 6d. Yaklaşan Atölye Seansları (önümüzdeki 21 gün)
        if (!await context.Sessions.AnyAsync())
        {
            var services = await context.Services
                .Include(s => s.AvailabilityRules)
                .Where(s => s.IsActive)
                .ToListAsync();

            var today = DateOnly.FromDateTime(DateTime.UtcNow.Date);
            foreach (var svc in services)
            {
                for (var d = 1; d <= 21; d++)
                {
                    var date = today.AddDays(d);
                    foreach (var rule in svc.AvailabilityRules.Where(r => r.IsActive && r.DayOfWeek == date.DayOfWeek))
                    {
                        var startsAt = new DateTimeOffset(date.ToDateTime(rule.StartTime), TimeSpan.FromHours(3)).ToUniversalTime();
                        var endsAt = new DateTimeOffset(date.ToDateTime(rule.EndTime), TimeSpan.FromHours(3)).ToUniversalTime();
                        context.Sessions.Add(new Session
                        {
                            ServiceId = svc.Id,
                            LocationId = svc.LocationId,
                            StartsAt = startsAt,
                            EndsAt = endsAt,
                            Capacity = svc.DefaultCapacity,
                            BookedCount = 0,
                            IsActive = true
                        });
                    }
                }
            }
            await context.SaveChangesAsync();
        }

        // 6e. CMS Sayfaları (Hakkımızda, SSS, KVKK, Mesafeli Satış, İade)
        if (!await context.Pages.IgnoreQueryFilters().AnyAsync())
        {
            var pages = new (string Slug, string TitleTr, string BodyTr, string TitleEn, string BodyEn)[]
            {
                (
                    "hakkimizda",
                    "Hakkımızda",
                    "## Toprak, Ateş ve Sabır\n\nModa'daki atölyemizde her parçayı çömlekçi çarkında tek tek şekillendiriyor, doğal minerallerden hazırladığımız sırlarla 1240°C'de pişiriyoruz.\n\n- Yüzde 100 el yapımı taş seramik (stoneware)\n- Gıdaya uygun, kurşunsuz sır reçeteleri\n- Haftalık çömlekçi çarkı ve el şekillendirme atölyeleri",
                    "About Us",
                    "## Earth, Fire and Patience\n\nAt our Moda studio, every piece is wheel-thrown by hand and fired to 1240°C using lead-free mineral glazes.\n\n- 100% handmade stoneware ceramics\n- Food-safe, lead-free studio glazes\n- Weekly pottery wheel and hand-building workshops"
                ),
                (
                    "sss",
                    "Sıkça Sorulan Sorular",
                    "### Ürünler bulaşık makinesinde yıkanabilir mi?\nEvet, tüm sofra serisi taş seramik ürünlerimiz yüksek dereceli sırlı olduğu için bulaşık makinesinde yıkanabilir.\n\n### Kargo kırılma garantisi var mı?\nTüm siparişler özel petekli koruyucu ambalajla gönderilir; kargoda hasar görmesi halinde ücretsiz yenisi gönderilir.",
                    "Frequently Asked Questions",
                    "### Are pieces dishwasher safe?\nYes, our stoneware tableware is high-fired and dishwasher safe.\n\n### What if an item breaks in transit?\nEvery parcel is carefully cushioned; any transit damage is replaced free of charge."
                ),
                (
                    "kvkk",
                    "KVKK Aydınlatma Metni",
                    "6698 sayılı Kişisel Verilerin Korunması Kanunu kapsamında sipariş, teslimat ve atölye rezervasyon süreçleriniz için yalnızca gerekli iletişim ve adres verileri işlenir. Hesabınızdan verilerinizi silebilir veya anonimleştirme talep edebilirsiniz.",
                    "Privacy & Data Protection",
                    "We process only essential contact and delivery data required to fulfill orders and workshop bookings. You may request account deletion or anonymization at any time."
                ),
                (
                    "mesafeli-satis",
                    "Mesafeli Satış Sözleşmesi",
                    "İşbu sözleşme, Toprak & Sır Atölye ile alıcı arasında elektronik ortamda kurulan ürün satışı ve atölye hizmeti şartlarını düzenler. Teslimat süresi stoklu ürünlerde 2-4 iş günü, ön sipariş ürünlerde belirtilen üretim süresidir.",
                    "Distance Sales Agreement",
                    "This agreement governs online product purchases and workshop reservations with Toprak & Sır Studio. In-stock orders ship within 2-4 business days."
                ),
                (
                    "iade",
                    "İptal ve İade Koşulları",
                    "Teslimattan itibaren 14 gün içinde kullanılmamış ve orijinal ambalajındaki ürünler için Hesabım > Siparişlerim ekranından iade talebi oluşturabilirsiniz. Kişiye özel siparişlerde üretime başlandıktan sonra iptal yapılamaz.",
                    "Cancellation & Returns",
                    "Unused items in original packaging may be returned within 14 days via My Account > Orders. Custom-made orders cannot be cancelled once production begins."
                )
            };

            var now = DateTimeOffset.UtcNow;
            foreach (var p in pages)
            {
                context.Pages.Add(new Page
                {
                    Slug = p.Slug,
                    IsPublished = true,
                    PublishedAt = now,
                    Translations =
                    {
                        new PageTranslation { Locale = "tr", Title = p.TitleTr, Body = p.BodyTr },
                        new PageTranslation { Locale = "en", Title = p.TitleEn, Body = p.BodyEn }
                    }
                });
            }
            await context.SaveChangesAsync();
        }

        // 6f. Blog Yazıları
        if (!await context.BlogPosts.IgnoreQueryFilters().AnyAsync())
        {
            var now = DateTimeOffset.UtcNow;
            var posts = new[]
            {
                (
                    File: "workshop-wheel.jpg",
                    SlugTr: "comlekci-carkinda-ilk-gun",
                    TitleTr: "Çömlekçi Çarkında İlk Gün: Merkeze Almanın Sırrı",
                    ExcerptTr: "Toprağı çarkın merkezine alırken nefes, hız ve el pozisyonunun önemi.",
                    BodyTr: "Çömlekçi çarkına ilk kez oturduğunuzda en önemli aşama kili merkeze almaktır. Dirseklerinizi gövdenize sabitleyip çark hızını sabit tutarak toprağa nazikçe yön verebilirsiniz.",
                    SlugEn: "first-day-on-the-pottery-wheel",
                    TitleEn: "First Day on the Pottery Wheel: Centering Clay",
                    ExcerptEn: "Why posture, steady breathing, and patience matter most when centering.",
                    BodyEn: "Centering clay is the foundation of every wheel-thrown vessel. Anchor your elbows, keep the wheel at a steady medium speed, and guide the clay gently."
                ),
                (
                    File: "teapot-ceramic.jpg",
                    SlugTr: "tas-seramik-ve-sir-sanati",
                    TitleTr: "Taş Seramik (Stoneware) Nedir, Neden Tercih Edilir?",
                    ExcerptTr: "1240 derecede pişen gözeneksiz taş seramiğin günlük kullanımdaki avantajları.",
                    BodyTr: "Taş seramik yüksek pişirim sıcaklığı sayesinde su geçirmez, dayanıklı ve ısıyı uzun süre koruyan bir yapıya kavuşur. Kahve ve çay demliklerinde aromayı bozmaz.",
                    SlugEn: "understanding-stoneware-and-glazes",
                    TitleEn: "Understanding Stoneware & Natural Glazes",
                    ExcerptEn: "Why high-fired stoneware at 1240°C excels for everyday tableware.",
                    BodyEn: "Fired at 1240°C, stoneware vitrifies into a dense, durable surface that retains warmth and never absorbs flavors."
                ),
                (
                    File: "vase-cobalt.jpg",
                    SlugTr: "el-yapimi-seramik-bakim-rehberi",
                    TitleTr: "El Yapımı Seramiklerin Bakım Rehberi",
                    ExcerptTr: "Sırlı ve ham yüzeyli seramik parçalarınızı uzun yıllar korumanın yolları.",
                    BodyTr: "Ani ısı şoklarından kaçınmak ve mat sırlı parçalarda yumuşak sünger kullanmak seramiklerinizin dokusunu ilk günkü gibi korur.",
                    SlugEn: "caring-for-handmade-ceramics",
                    TitleEn: "How to Care for Handmade Ceramics",
                    ExcerptEn: "Simple habits to preserve glazes and raw clay rims for decades.",
                    BodyEn: "Avoid sudden thermal shock and use gentle sponges on matte glazes to keep your pieces timeless."
                )
            };

            foreach (var post in posts)
            {
                var key = await TryUploadSeedAssetAsync(imageStorage, post.File);
                context.BlogPosts.Add(new BlogPost
                {
                    AuthorId = Guid.Empty,
                    FeaturedImageStorageKey = key,
                    IsPublished = true,
                    PublishedAt = now,
                    Translations =
                    {
                        new BlogPostTranslation { Locale = "tr", Title = post.TitleTr, Slug = post.SlugTr, Excerpt = post.ExcerptTr, Body = post.BodyTr },
                        new BlogPostTranslation { Locale = "en", Title = post.TitleEn, Slug = post.SlugEn, Excerpt = post.ExcerptEn, Body = post.BodyEn }
                    }
                });
            }
            await context.SaveChangesAsync();
        }

        // 6g. Galeri Öğeleri
        if (!await context.GalleryItems.IgnoreQueryFilters().AnyAsync())
        {
            var gallery = new[]
            {
                ("hero-ceramic.jpg", 1, "Moda Atölye Rafı", "Morning light at Moda Studio"),
                ("workshop-wheel.jpg", 2, "Çark Başında Şekillendirme", "Wheel throwing session"),
                ("vase-cobalt.jpg", 3, "Kobalt Sır Denemeleri", "Cobalt glaze study"),
                ("plate-set.jpg", 4, "Adaçayı Sofra Serisi", "Sage stoneware plates"),
                ("teapot-ceramic.jpg", 5, "Bambu Saplı Demlik", "Bamboo handle teapot"),
                ("candle-holder.jpg", 6, "Mat Fildişi Şamdan", "Matte ivory candle holder")
            };

            foreach (var (file, order, trTitle, enTitle) in gallery)
            {
                var key = await TryUploadSeedAssetAsync(imageStorage, file);
                if (key is null) continue;
                context.GalleryItems.Add(new GalleryItem
                {
                    StorageKey = key,
                    SortOrder = order,
                    IsPublished = true,
                    Translations =
                    {
                        new GalleryItemTranslation { Locale = "tr", Title = trTitle, Caption = trTitle },
                        new GalleryItemTranslation { Locale = "en", Title = enTitle, Caption = enTitle }
                    }
                });
            }
            await context.SaveChangesAsync();
        }
    }
}
