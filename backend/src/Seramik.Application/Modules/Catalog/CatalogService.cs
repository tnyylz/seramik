using Microsoft.EntityFrameworkCore;
using Seramik.Application.Common.Interfaces;
using Seramik.Domain.Modules.Catalog;
using Seramik.Domain.Modules.Inventory;

namespace Seramik.Application.Modules.Catalog;

public sealed class CatalogService : ICatalogService
{
    private const string CatalogVersionKey = "catalog:version";
    private static readonly TimeSpan ListCacheTtl = TimeSpan.FromSeconds(60);

    private readonly IAppDbContext _db;
    private readonly IImageStorage _imageStorage;
    private readonly ICacheService _cache;

    public CatalogService(IAppDbContext db, IImageStorage imageStorage, ICacheService cache)
    {
        _db = db;
        _imageStorage = imageStorage;
        _cache = cache;
    }

    public async Task<IReadOnlyList<CategoryDto>> GetCategoriesAsync(string locale = "tr", CancellationToken ct = default)
    {
        var normalizedLocale = NormalizeLocale(locale);
        var cacheKey = $"catalog:categories:{normalizedLocale}";

        var cached = await _cache.GetAsync<List<CategoryDto>>(cacheKey, ct);
        if (cached is not null)
        {
            return cached;
        }

        var categories = await _db.Categories
            .AsNoTracking()
            .Where(c => c.IsActive)
            .Include(c => c.Translations)
            .OrderBy(c => c.SortOrder)
            .ToListAsync(ct);

        var result = categories.Select(c =>
        {
            var tr = PickCategoryTranslation(c.Translations, normalizedLocale);
            return new CategoryDto(
                c.Id,
                c.ParentCategoryId,
                tr?.Name ?? string.Empty,
                tr?.Slug ?? string.Empty,
                tr?.Description,
                tr?.MetaTitle,
                tr?.MetaDescription,
                string.IsNullOrEmpty(c.ImageStorageKey) ? null : _imageStorage.GetUrl(c.ImageStorageKey, ImageSize.Medium),
                c.SortOrder);
        }).ToList();

        await _cache.SetAsync(cacheKey, result, ListCacheTtl, ct);
        return result;
    }

    public async Task<IReadOnlyList<CollectionDto>> GetCollectionsAsync(string locale = "tr", CancellationToken ct = default)
    {
        var normalizedLocale = NormalizeLocale(locale);
        var cacheKey = $"catalog:collections:{normalizedLocale}";

        var cached = await _cache.GetAsync<List<CollectionDto>>(cacheKey, ct);
        if (cached is not null)
        {
            return cached;
        }

        var collections = await _db.Collections
            .AsNoTracking()
            .Where(c => c.IsActive)
            .Include(c => c.Translations)
            .OrderBy(c => c.SortOrder)
            .ToListAsync(ct);

        var result = collections.Select(c =>
        {
            var tr = c.Translations.FirstOrDefault(t => t.Locale == normalizedLocale)
                     ?? c.Translations.FirstOrDefault(t => t.Locale == "tr")
                     ?? c.Translations.FirstOrDefault();

            return new CollectionDto(
                c.Id,
                c.Slug,
                tr?.Name ?? c.Slug,
                tr?.Description,
                null,
                c.SortOrder);
        }).ToList();

        await _cache.SetAsync(cacheKey, result, ListCacheTtl, ct);
        return result;
    }

    public async Task<PagedResult<ProductListItemDto>> GetProductsAsync(ProductQueryParameters query, CancellationToken ct = default)
    {
        var normalizedLocale = NormalizeLocale(query.Locale);
        var version = await _cache.GetOrSetAsync(
            CatalogVersionKey,
            _ => Task.FromResult("1"),
            TimeSpan.FromHours(12),
            ct);

        var cacheKey = $"catalog:products:v{version}:{normalizedLocale}:{query.CategorySlug}:{query.CollectionSlug}:{query.TagSlug}:{query.Sort}:{query.Page}:{query.PageSize}";

        return await _cache.GetOrSetAsync(cacheKey, async token =>
        {
            var q = _db.Products
                .AsNoTracking()
                .Where(p => p.IsActive && p.Category.IsActive);

            if (!string.IsNullOrWhiteSpace(query.CategorySlug))
            {
                var catSlug = query.CategorySlug.Trim().ToLowerInvariant();
                q = q.Where(p => p.Category.Translations.Any(t => t.Slug == catSlug));
            }

            if (!string.IsNullOrWhiteSpace(query.CollectionSlug))
            {
                var colSlug = query.CollectionSlug.Trim().ToLowerInvariant();
                q = q.Where(p => p.CollectionProducts.Any(cp => cp.Collection.Slug == colSlug));
            }

            if (!string.IsNullOrWhiteSpace(query.TagSlug))
            {
                var tagSlug = query.TagSlug.Trim().ToLowerInvariant();
                q = q.Where(p => p.ProductTags.Any(pt => pt.Tag.Slug == tagSlug));
            }

            var totalCount = await q.CountAsync(token);

            q = (query.Sort?.ToLowerInvariant()) switch
            {
                "newest" => q.OrderByDescending(p => p.CreatedAt),
                "price_asc" => q.OrderBy(p => p.BasePrice).ThenBy(p => p.SortOrder),
                "price_desc" => q.OrderByDescending(p => p.BasePrice).ThenBy(p => p.SortOrder),
                _ => q.OrderBy(p => p.SortOrder).ThenByDescending(p => p.CreatedAt)
            };

            var products = await q
                .Skip((query.Page - 1) * query.PageSize)
                .Take(query.PageSize)
                .Include(p => p.Translations)
                .Include(p => p.Images)
                .Include(p => p.Category)
                    .ThenInclude(c => c.Translations)
                .ToListAsync(token);

            var productIds = products.Select(p => p.Id).ToList();
            var stockByProduct = await _db.StockItems
                .AsNoTracking()
                .Where(s => s.ProductId != null && productIds.Contains(s.ProductId.Value))
                .GroupBy(s => s.ProductId!.Value)
                .Select(g => new
                {
                    ProductId = g.Key,
                    Available = g.Sum(x => x.QuantityOnHand - x.QuantityReserved)
                })
                .ToDictionaryAsync(x => x.ProductId, x => Math.Max(0, x.Available), token);

            var items = products.Select(p =>
            {
                var pTr = PickProductTranslation(p.Translations, normalizedLocale);
                var cTr = PickCategoryTranslation(p.Category.Translations, normalizedLocale);
                var primaryImg = p.Images.OrderByDescending(i => i.IsPrimary).ThenBy(i => i.SortOrder).FirstOrDefault();

                return new ProductListItemDto(
                    p.Id,
                    pTr?.Name ?? string.Empty,
                    pTr?.Slug ?? string.Empty,
                    p.ProductType,
                    p.PreOrderEnabled,
                    p.EstimatedProductionDays,
                    p.BasePrice,
                    p.Currency,
                    stockByProduct.GetValueOrDefault(p.Id, 0),
                    cTr?.Name ?? string.Empty,
                    cTr?.Slug ?? string.Empty,
                    primaryImg is null ? null : MapImage(primaryImg, normalizedLocale));
            }).ToList();

            return new PagedResult<ProductListItemDto>(items, totalCount, query.Page, query.PageSize);
        }, ListCacheTtl, ct);
    }

    public async Task<ProductDetailDto?> GetProductBySlugAsync(string slug, string locale = "tr", CancellationToken ct = default)
    {
        var normalizedLocale = NormalizeLocale(locale);
        var normalizedSlug = slug.Trim().ToLowerInvariant();

        var product = await _db.Products
            .AsNoTracking()
            .Where(p => p.IsActive && p.Translations.Any(t => t.Slug == normalizedSlug))
            .Include(p => p.Translations)
            .Include(p => p.Category)
                .ThenInclude(c => c.Translations)
            .Include(p => p.Images.OrderBy(i => i.SortOrder))
            .Include(p => p.Variants.Where(v => v.IsActive).OrderBy(v => v.SortOrder))
            .Include(p => p.ProductTags)
                .ThenInclude(pt => pt.Tag)
            .FirstOrDefaultAsync(ct);

        if (product is null)
        {
            return null;
        }

        var stockItems = await _db.StockItems
            .AsNoTracking()
            .Where(s => s.ProductId == product.Id)
            .ToListAsync(ct);

        var pTr = PickProductTranslation(product.Translations, normalizedLocale);
        var cTr = PickCategoryTranslation(product.Category.Translations, normalizedLocale);

        var variantDtos = product.Variants.Select(v =>
        {
            var vStock = stockItems.Where(s => s.ProductVariantId == v.Id)
                .Sum(s => s.QuantityOnHand - s.QuantityReserved);
            return new ProductVariantDto(
                v.Id,
                v.Sku,
                v.OptionName,
                v.OptionValue,
                v.Price,
                v.Currency,
                Math.Max(0, vStock),
                v.IsActive,
                v.SortOrder);
        }).ToList();

        var totalAvailableStock = stockItems.Sum(s => Math.Max(0, s.QuantityOnHand - s.QuantityReserved));

        return new ProductDetailDto(
            product.Id,
            product.CategoryId,
            cTr?.Name ?? string.Empty,
            cTr?.Slug ?? string.Empty,
            pTr?.Name ?? string.Empty,
            pTr?.Slug ?? normalizedSlug,
            pTr?.Description,
            pTr?.MetaTitle,
            pTr?.MetaDescription,
            product.ProductType,
            product.PreOrderEnabled,
            product.EstimatedProductionDays,
            product.BasePrice,
            product.Currency,
            totalAvailableStock,
            product.Images.OrderBy(i => i.SortOrder).Select(i => MapImage(i, normalizedLocale)).ToList(),
            variantDtos,
            product.ProductTags.Select(pt => pt.Tag.Name).ToList());
    }

    // --- Admin Operations ---

    public async Task<Guid> CreateCategoryAsync(UpsertCategoryRequest request, CancellationToken ct = default)
    {
        var category = new Category
        {
            ParentCategoryId = request.ParentCategoryId,
            ImageStorageKey = request.ImageStorageKey,
            SortOrder = request.SortOrder,
            IsActive = request.IsActive,
            Translations = request.Translations.Select(t => new CategoryTranslation
            {
                Locale = t.Locale.ToLowerInvariant(),
                Name = t.Name.Trim(),
                Slug = t.Slug.Trim().ToLowerInvariant(),
                Description = t.Description,
                MetaTitle = t.MetaTitle,
                MetaDescription = t.MetaDescription
            }).ToList()
        };

        _db.Categories.Add(category);
        await _db.SaveChangesAsync(ct);
        await InvalidateCatalogCacheAsync(ct);
        return category.Id;
    }

    public async Task UpdateCategoryAsync(Guid id, UpsertCategoryRequest request, CancellationToken ct = default)
    {
        var category = await _db.Categories
            .Include(c => c.Translations)
            .FirstOrDefaultAsync(c => c.Id == id, ct)
            ?? throw new KeyNotFoundException("Kategori bulunamadı.");

        category.ParentCategoryId = request.ParentCategoryId;
        category.ImageStorageKey = request.ImageStorageKey;
        category.SortOrder = request.SortOrder;
        category.IsActive = request.IsActive;

        foreach (var t in request.Translations)
        {
            var locale = t.Locale.ToLowerInvariant();
            var existing = category.Translations.FirstOrDefault(x => x.Locale == locale);
            if (existing is null)
            {
                category.Translations.Add(new CategoryTranslation
                {
                    Locale = locale,
                    Name = t.Name.Trim(),
                    Slug = t.Slug.Trim().ToLowerInvariant(),
                    Description = t.Description,
                    MetaTitle = t.MetaTitle,
                    MetaDescription = t.MetaDescription
                });
            }
            else
            {
                existing.Name = t.Name.Trim();
                existing.Slug = t.Slug.Trim().ToLowerInvariant();
                existing.Description = t.Description;
                existing.MetaTitle = t.MetaTitle;
                existing.MetaDescription = t.MetaDescription;
            }
        }

        await _db.SaveChangesAsync(ct);
        await InvalidateCatalogCacheAsync(ct);
    }

    public async Task DeleteCategoryAsync(Guid id, CancellationToken ct = default)
    {
        var category = await _db.Categories.FindAsync([id], ct)
            ?? throw new KeyNotFoundException("Kategori bulunamadı.");
        category.IsDeleted = true;
        category.IsActive = false;
        await _db.SaveChangesAsync(ct);
        await InvalidateCatalogCacheAsync(ct);
    }

    public async Task<Guid> CreateProductAsync(UpsertProductRequest request, CancellationToken ct = default)
    {
        var categoryExists = await _db.Categories.AnyAsync(c => c.Id == request.CategoryId, ct);
        if (!categoryExists)
        {
            throw new InvalidOperationException("Belirtilen kategori bulunamadı.");
        }

        var product = new Product
        {
            CategoryId = request.CategoryId,
            ProductType = request.ProductType,
            PreOrderEnabled = request.PreOrderEnabled,
            EstimatedProductionDays = request.EstimatedProductionDays,
            BasePrice = request.BasePrice,
            Currency = request.Currency.ToUpperInvariant(),
            SortOrder = request.SortOrder,
            IsActive = request.IsActive,
            Translations = request.Translations.Select(t => new ProductTranslation
            {
                Locale = t.Locale.ToLowerInvariant(),
                Name = t.Name.Trim(),
                Slug = t.Slug.Trim().ToLowerInvariant(),
                Description = t.Description,
                MetaTitle = t.MetaTitle,
                MetaDescription = t.MetaDescription
            }).ToList()
        };

        if (request.TagIds is { Count: > 0 })
        {
            foreach (var tagId in request.TagIds.Distinct())
            {
                product.ProductTags.Add(new ProductTag { TagId = tagId });
            }
        }

        if (request.CollectionIds is { Count: > 0 })
        {
            foreach (var colId in request.CollectionIds.Distinct())
            {
                product.CollectionProducts.Add(new CollectionProduct { CollectionId = colId });
            }
        }

        _db.Products.Add(product);

        // Tekil veya temel stok satırı oluştur
        var stockItem = new StockItem
        {
            ProductId = product.Id,
            QuantityOnHand = request.ProductType == ProductType.Unique
                ? Math.Min(1, request.InitialStockOnHand)
                : request.InitialStockOnHand,
            QuantityReserved = 0
        };
        _db.StockItems.Add(stockItem);

        await _db.SaveChangesAsync(ct);
        await InvalidateCatalogCacheAsync(ct);
        return product.Id;
    }

    public async Task UpdateProductAsync(Guid id, UpsertProductRequest request, CancellationToken ct = default)
    {
        var product = await _db.Products
            .Include(p => p.Translations)
            .FirstOrDefaultAsync(p => p.Id == id, ct)
            ?? throw new KeyNotFoundException("Ürün bulunamadı.");

        product.CategoryId = request.CategoryId;
        product.ProductType = request.ProductType;
        product.PreOrderEnabled = request.PreOrderEnabled;
        product.EstimatedProductionDays = request.EstimatedProductionDays;
        product.BasePrice = request.BasePrice;
        product.Currency = request.Currency.ToUpperInvariant();
        product.SortOrder = request.SortOrder;
        product.IsActive = request.IsActive;

        foreach (var t in request.Translations)
        {
            var locale = t.Locale.ToLowerInvariant();
            var existing = product.Translations.FirstOrDefault(x => x.Locale == locale);
            if (existing is null)
            {
                product.Translations.Add(new ProductTranslation
                {
                    Locale = locale,
                    Name = t.Name.Trim(),
                    Slug = t.Slug.Trim().ToLowerInvariant(),
                    Description = t.Description,
                    MetaTitle = t.MetaTitle,
                    MetaDescription = t.MetaDescription
                });
            }
            else
            {
                existing.Name = t.Name.Trim();
                existing.Slug = t.Slug.Trim().ToLowerInvariant();
                existing.Description = t.Description;
                existing.MetaTitle = t.MetaTitle;
                existing.MetaDescription = t.MetaDescription;
            }
        }

        await _db.SaveChangesAsync(ct);
        await InvalidateCatalogCacheAsync(ct);
    }

    public async Task DeleteProductAsync(Guid id, CancellationToken ct = default)
    {
        var product = await _db.Products.FindAsync([id], ct)
            ?? throw new KeyNotFoundException("Ürün bulunamadı.");
        product.IsDeleted = true;
        product.IsActive = false;
        await _db.SaveChangesAsync(ct);
        await InvalidateCatalogCacheAsync(ct);
    }

    public async Task<Guid> CreateVariantAsync(Guid productId, UpsertVariantRequest request, CancellationToken ct = default)
    {
        var product = await _db.Products.FindAsync([productId], ct)
            ?? throw new KeyNotFoundException("Ürün bulunamadı.");

        if (product.ProductType == ProductType.Unique)
        {
            throw new InvalidOperationException("Tek seferlik (Unique) ürünlere varyasyon eklenemez.");
        }

        var variant = new ProductVariant
        {
            ProductId = productId,
            Sku = request.Sku.Trim(),
            OptionName = request.OptionName.Trim(),
            OptionValue = request.OptionValue.Trim(),
            Price = request.Price,
            Currency = request.Currency.ToUpperInvariant(),
            IsActive = request.IsActive,
            SortOrder = request.SortOrder
        };

        _db.ProductVariants.Add(variant);
        _db.StockItems.Add(new StockItem
        {
            ProductId = productId,
            ProductVariantId = variant.Id,
            QuantityOnHand = request.InitialStockOnHand ?? 0,
            QuantityReserved = 0
        });

        await _db.SaveChangesAsync(ct);
        await InvalidateCatalogCacheAsync(ct);
        return variant.Id;
    }

    public async Task UpdateVariantAsync(Guid productId, Guid variantId, UpsertVariantRequest request, CancellationToken ct = default)
    {
        var variant = await _db.ProductVariants
            .FirstOrDefaultAsync(v => v.Id == variantId && v.ProductId == productId, ct)
            ?? throw new KeyNotFoundException("Varyasyon bulunamadı.");

        variant.Sku = request.Sku.Trim();
        variant.OptionName = request.OptionName.Trim();
        variant.OptionValue = request.OptionValue.Trim();
        variant.Price = request.Price;
        variant.Currency = request.Currency.ToUpperInvariant();
        variant.IsActive = request.IsActive;
        variant.SortOrder = request.SortOrder;

        await _db.SaveChangesAsync(ct);
        await InvalidateCatalogCacheAsync(ct);
    }

    public async Task DeleteVariantAsync(Guid productId, Guid variantId, CancellationToken ct = default)
    {
        var variant = await _db.ProductVariants
            .FirstOrDefaultAsync(v => v.Id == variantId && v.ProductId == productId, ct)
            ?? throw new KeyNotFoundException("Varyasyon bulunamadı.");
        variant.IsActive = false;
        await _db.SaveChangesAsync(ct);
        await InvalidateCatalogCacheAsync(ct);
    }

    public async Task<ProductImageDto> AddProductImageAsync(
        Guid productId,
        Stream fileStream,
        string originalFileName,
        string? altTextTr,
        string? altTextEn,
        int sortOrder,
        bool isPrimary,
        Guid? productVariantId,
        CancellationToken ct = default)
    {
        var productExists = await _db.Products.AnyAsync(p => p.Id == productId, ct);
        if (!productExists)
        {
            throw new KeyNotFoundException("Ürün bulunamadı.");
        }

        var uploadResult = await _imageStorage.UploadAsync(fileStream, originalFileName, ct);
        var largeVariant = uploadResult.Variants.First(v => v.Size == ImageSize.Large);

        if (isPrimary)
        {
            var existingPrimaries = await _db.ProductImages
                .Where(i => i.ProductId == productId && i.IsPrimary)
                .ToListAsync(ct);
            foreach (var img in existingPrimaries)
            {
                img.IsPrimary = false;
            }
        }

        var productImage = new ProductImage
        {
            ProductId = productId,
            ProductVariantId = productVariantId,
            StorageKey = uploadResult.StorageKey,
            Width = largeVariant.Width,
            Height = largeVariant.Height,
            AltTextTr = altTextTr,
            AltTextEn = altTextEn,
            SortOrder = sortOrder,
            IsPrimary = isPrimary
        };

        _db.ProductImages.Add(productImage);
        await _db.SaveChangesAsync(ct);
        await InvalidateCatalogCacheAsync(ct);

        return MapImage(productImage, "tr");
    }

    public async Task DeleteProductImageAsync(Guid productId, Guid imageId, CancellationToken ct = default)
    {
        var image = await _db.ProductImages
            .FirstOrDefaultAsync(i => i.Id == imageId && i.ProductId == productId, ct)
            ?? throw new KeyNotFoundException("Görsel bulunamadı.");

        _db.ProductImages.Remove(image);
        await _db.SaveChangesAsync(ct);
        await _imageStorage.DeleteAsync(image.StorageKey, ct);
        await InvalidateCatalogCacheAsync(ct);
    }

    public async Task AdjustStockAsync(AdjustStockRequest request, Guid? actorId, CancellationToken ct = default)
    {
        var stockItem = await _db.StockItems.FirstOrDefaultAsync(
            s => s.ProductId == request.ProductId && s.ProductVariantId == request.ProductVariantId,
            ct);

        if (stockItem is null)
        {
            if (request.QuantityDelta < 0)
            {
                throw new InvalidOperationException("Stok kaydı bulunamadı; negatif düşüm yapılamaz.");
            }

            stockItem = new StockItem
            {
                ProductId = request.ProductId,
                ProductVariantId = request.ProductVariantId,
                QuantityOnHand = request.QuantityDelta,
                QuantityReserved = 0
            };
            _db.StockItems.Add(stockItem);
        }
        else
        {
            var nextOnHand = stockItem.QuantityOnHand + request.QuantityDelta;
            if (nextOnHand < stockItem.QuantityReserved)
            {
                throw new InvalidOperationException("Mevcut stok, rezerve edilmiş miktarın altına düşemez.");
            }
            stockItem.QuantityOnHand = nextOnHand;
        }

        _db.StockMovements.Add(new StockMovement
        {
            StockItemId = stockItem.Id,
            MovementType = StockMovementType.Adjustment,
            Quantity = request.QuantityDelta,
            ReferenceType = "AdminAdjustment",
            Note = request.Note,
            ActorId = actorId
        });

        await _db.SaveChangesAsync(ct);
        await InvalidateCatalogCacheAsync(ct);
    }

    // --- Helpers ---

    private ProductImageDto MapImage(ProductImage img, string locale)
    {
        var alt = locale == "en" && !string.IsNullOrWhiteSpace(img.AltTextEn)
            ? img.AltTextEn
            : img.AltTextTr;

        return new ProductImageDto(
            img.Id,
            img.StorageKey,
            _imageStorage.GetUrl(img.StorageKey, ImageSize.Small),
            _imageStorage.GetUrl(img.StorageKey, ImageSize.Medium),
            _imageStorage.GetUrl(img.StorageKey, ImageSize.Large),
            img.Width,
            img.Height,
            alt,
            img.SortOrder,
            img.IsPrimary,
            img.ProductVariantId);
    }

    private static string NormalizeLocale(string? locale) =>
        string.Equals(locale, "en", StringComparison.OrdinalIgnoreCase) ? "en" : "tr";

    private static ProductTranslation? PickProductTranslation(ICollection<ProductTranslation> translations, string locale)
    {
        if (locale == "en")
        {
            var en = translations.FirstOrDefault(t => t.Locale == "en");
            if (en is not null && !string.IsNullOrWhiteSpace(en.Name))
            {
                return en;
            }
        }
        return translations.FirstOrDefault(t => t.Locale == "tr") ?? translations.FirstOrDefault();
    }

    private static CategoryTranslation? PickCategoryTranslation(ICollection<CategoryTranslation> translations, string locale)
    {
        if (locale == "en")
        {
            var en = translations.FirstOrDefault(t => t.Locale == "en");
            if (en is not null && !string.IsNullOrWhiteSpace(en.Name))
            {
                return en;
            }
        }
        return translations.FirstOrDefault(t => t.Locale == "tr") ?? translations.FirstOrDefault();
    }

    private async Task InvalidateCatalogCacheAsync(CancellationToken ct)
    {
        await _cache.RemoveAsync("catalog:categories:tr", ct);
        await _cache.RemoveAsync("catalog:categories:en", ct);
        await _cache.RemoveAsync("catalog:collections:tr", ct);
        await _cache.RemoveAsync("catalog:collections:en", ct);
        await _cache.SetAsync(CatalogVersionKey, Guid.NewGuid().ToString("N"), TimeSpan.FromHours(12), ct);
    }
}
