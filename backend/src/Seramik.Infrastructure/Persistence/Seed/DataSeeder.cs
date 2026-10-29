using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Seramik.Domain.Modules.Bookings;
using Seramik.Domain.Modules.Catalog;
using Seramik.Domain.Modules.Inventory;
using Seramik.Infrastructure.Identity;

namespace Seramik.Infrastructure.Persistence.Seed;

public static class DataSeeder
{
    public static async Task SeedAsync(IServiceProvider serviceProvider)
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
                        Description = "2 saatlik temel çark eğitimi ve kendi formunuzu şekillendirme deneyimi."
                    },
                    new ServiceTranslation
                    {
                        Locale = "en",
                        Name = "Pottery Wheel Workshop Experience",
                        Description = "2-hour beginner pottery wheel throwing workshop."
                    }
                }
            };
            context.Services.Add(service);
            await context.SaveChangesAsync();
        }
    }
}
