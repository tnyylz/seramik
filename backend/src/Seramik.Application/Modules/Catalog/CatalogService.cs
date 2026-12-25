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

        var cacheKey = $"catalog:products:v{version}:{normalizedLocale}:{query.CategorySlug}:{query.CollectionSlug}:{query.TagSlug}:{query.Search?.Trim().ToLowerInvariant()}:{query.MinPrice}:{query.MaxPrice}:{query.InStockOnly}:{query.Sort}:{query.Page}:{query.PageSize}";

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

            if (!string.IsNullOrWhiteSpace(query.Search))
            {
                var term = query.Search.Trim().ToLowerInvariant();
                q = q.Where(p => p.Translations.Any(t =>
                    t.Name.ToLower().Contains(term) ||
                    (t.Description != null && t.Description.ToLower().Contains(term))));
            }

            if (query.MinPrice.HasValue)
            {
                q = q.Where(p => p.BasePrice >= query.MinPrice.Value);
            }

            if (query.MaxPrice.HasValue)
            {
                q = q.Where(p => p.BasePrice <= query.MaxPrice.Value);
            }

            if (query.InStockOnly)
            {
                var inStockProductIds = _db.StockItems
                    .AsNoTracking()
                    .Where(s => s.ProductId != null && (s.QuantityOnHand - s.QuantityReserved) > 0)
                    .Select(s => s.ProductId!.Value);
                q = q.Where(p => inStockProductIds.Contains(p.Id));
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

            var items = await MapProductsToListItemsAsync(products, normalizedLocale, token);

            return new PagedResult<ProductListItemDto>(items, totalCount, query.Page, query.PageSize);
        }, ListCacheTtl, ct);
    }

    public async Task<ProductRecommendationsDto> GetProductRecommendationsAsync(
        Guid productId,
        string locale = "tr",
        CancellationToken ct = default)
    {
        var normalizedLocale = NormalizeLocale(locale);
        var categoryId = await _db.Products
            .AsNoTracking()
            .Where(p => p.Id == productId && p.IsActive)
            .Select(p => (Guid?)p.CategoryId)
            .FirstOrDefaultAsync(ct);

        if (categoryId is null)
        {
            return new ProductRecommendationsDto([], []);
        }

        var similarProducts = await _db.Products
            .AsNoTracking()
            .Where(p => p.Id != productId && p.IsActive && p.Category.IsActive && p.CategoryId == categoryId.Value)
            .OrderBy(p => p.SortOrder)
            .ThenByDescending(p => p.CreatedAt)
            .Take(4)
            .Include(p => p.Translations)
            .Include(p => p.Images)
            .Include(p => p.Category)
                .ThenInclude(c => c.Translations)
            .ToListAsync(ct);

        var orderIdsWithProduct = _db.OrderItems
            .AsNoTracking()
            .Where(oi => oi.ProductId == productId)
            .Select(oi => oi.OrderId);

        var alsoBoughtIds = await _db.OrderItems
            .AsNoTracking()
            .Where(oi => oi.ProductId != null
                         && oi.ProductId != productId
                         && orderIdsWithProduct.Contains(oi.OrderId)
                         && oi.Order.Status != Domain.Modules.Orders.OrderStatus.Cancelled)
            .GroupBy(oi => oi.ProductId!.Value)
            .OrderByDescending(g => g.Count())
            .Select(g => g.Key)
            .Take(4)
            .ToListAsync(ct);

        var alsoBoughtProducts = alsoBoughtIds.Count > 0
            ? await _db.Products
                .AsNoTracking()
                .Where(p => alsoBoughtIds.Contains(p.Id) && p.IsActive && p.Category.IsActive)
                .Include(p => p.Translations)
                .Include(p => p.Images)
                .Include(p => p.Category)
                    .ThenInclude(c => c.Translations)
                .ToListAsync(ct)
            : [];

        var alsoBoughtOrdered = alsoBoughtIds
            .Select(id => alsoBoughtProducts.FirstOrDefault(p => p.Id == id))
            .Where(p => p is not null)
            .Cast<Product>()
            .ToList();

        var similarDtos = await MapProductsToListItemsAsync(similarProducts, normalizedLocale, ct);
        var alsoBoughtDtos = await MapProductsToListItemsAsync(alsoBoughtOrdered, normalizedLocale, ct);

        return new ProductRecommendationsDto(similarDtos, alsoBoughtDtos);
    }

    private async Task<List<ProductListItemDto>> MapProductsToListItemsAsync(
        IReadOnlyList<Product> products,
        string normalizedLocale,
        CancellationToken ct)
    {
        if (products.Count == 0)
        {
            return [];
        }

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
            .ToDictionaryAsync(x => x.ProductId, x => Math.Max(0, x.Available), ct);

        return products.Select(p =>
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
            .Include(p => p.ProductTags)
            .Include(p => p.CollectionProducts)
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

        if (request.TagIds is not null)
        {
            var targetTags = request.TagIds.Distinct().ToHashSet();
            var toRemove = product.ProductTags.Where(pt => !targetTags.Contains(pt.TagId)).ToList();
            foreach (var r in toRemove) product.ProductTags.Remove(r);
            var existingTags = product.ProductTags.Select(pt => pt.TagId).ToHashSet();
            foreach (var tid in targetTags.Where(tid => !existingTags.Contains(tid)))
            {
                product.ProductTags.Add(new ProductTag { TagId = tid });
            }
        }

        if (request.CollectionIds is not null)
        {
            var targetCols = request.CollectionIds.Distinct().ToHashSet();
            var toRemove = product.CollectionProducts.Where(cp => !targetCols.Contains(cp.CollectionId)).ToList();
            foreach (var r in toRemove) product.CollectionProducts.Remove(r);
            var existingCols = product.CollectionProducts.Select(cp => cp.CollectionId).ToHashSet();
            foreach (var cid in targetCols.Where(cid => !existingCols.Contains(cid)))
            {
                product.CollectionProducts.Add(new CollectionProduct { CollectionId = cid });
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

        // Stok pozitifse "gelince haber ver" abonelerine tek seferlik bildirim kuyruğa al
        if (stockItem.QuantityOnHand - stockItem.QuantityReserved > 0)
        {
            var subs = await _db.BackInStockSubscriptions
                .Where(s => s.ProductId == request.ProductId &&
                            (s.ProductVariantId == null || s.ProductVariantId == request.ProductVariantId) &&
                            !s.IsNotified)
                .ToListAsync(ct);

            if (subs.Count > 0)
            {
                var prodName = await _db.ProductTranslations.AsNoTracking()
                    .Where(t => t.ProductId == request.ProductId && t.Locale == "tr")
                    .Select(t => t.Name)
                    .FirstOrDefaultAsync(ct) ?? "Ürün";

                var now = DateTimeOffset.UtcNow;
                foreach (var sub in subs)
                {
                    sub.IsNotified = true;
                    sub.NotifiedAt = now;
                    if (!string.IsNullOrWhiteSpace(sub.GuestEmail))
                    {
                        _db.EmailOutboxes.Add(new Domain.Modules.Notifications.EmailOutbox
                        {
                            ToAddress = sub.GuestEmail,
                            Subject = $"Tekrar Stokta: {prodName}",
                            HtmlBody = $"<p>Merhaba,</p><p>Takip ettiğiniz <strong>{prodName}</strong> yeniden stoğa girmiştir.</p><p>Toprak &amp; Sır</p>",
                            PlainTextBody = $"Takip ettiğiniz {prodName} yeniden stoğa girmiştir."
                        });
                    }
                }
            }
        }

        await _db.SaveChangesAsync(ct);
        await InvalidateCatalogCacheAsync(ct);
    }

    // --- Admin Queries & Extended CRUD ---

    public async Task<PagedResult<AdminProductListItemDto>> GetAdminProductsAsync(
        AdminProductQueryParameters query,
        CancellationToken ct = default)
    {
        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);

        var q = _db.Products.AsNoTracking()
            .Include(p => p.Translations)
            .Include(p => p.Category).ThenInclude(c => c.Translations)
            .Include(p => p.Variants)
            .Include(p => p.Images)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLowerInvariant();
            q = q.Where(p =>
                p.Translations.Any(t => t.Name.ToLower().Contains(term) || t.Slug.ToLower().Contains(term)) ||
                p.Variants.Any(v => v.Sku.ToLower().Contains(term)));
        }

        if (query.CategoryId.HasValue)
        {
            q = q.Where(p => p.CategoryId == query.CategoryId.Value);
        }

        if (query.ProductType.HasValue)
        {
            q = q.Where(p => p.ProductType == query.ProductType.Value);
        }

        if (query.IsActive.HasValue)
        {
            q = q.Where(p => p.IsActive == query.IsActive.Value);
        }

        var desc = string.Equals(query.SortDir, "desc", StringComparison.OrdinalIgnoreCase);
        q = (query.SortBy?.ToLowerInvariant()) switch
        {
            "price" => desc ? q.OrderByDescending(p => p.BasePrice) : q.OrderBy(p => p.BasePrice),
            "newest" => desc ? q.OrderByDescending(p => p.CreatedAt) : q.OrderBy(p => p.CreatedAt),
            "name" => desc
                ? q.OrderByDescending(p => p.Translations.Where(t => t.Locale == "tr").Select(t => t.Name).FirstOrDefault())
                : q.OrderBy(p => p.Translations.Where(t => t.Locale == "tr").Select(t => t.Name).FirstOrDefault()),
            _ => desc ? q.OrderByDescending(p => p.SortOrder).ThenByDescending(p => p.CreatedAt)
                      : q.OrderBy(p => p.SortOrder).ThenByDescending(p => p.CreatedAt)
        };

        var total = await q.CountAsync(ct);
        var products = await q.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);

        var productIds = products.Select(p => p.Id).ToList();
        var stockRows = await _db.StockItems.AsNoTracking()
            .Where(s => s.ProductId.HasValue && productIds.Contains(s.ProductId.Value))
            .ToListAsync(ct);

        var items = products.Select(p =>
        {
            var tr = PickProductTranslation(p.Translations, "tr");
            var catTr = PickCategoryTranslation(p.Category.Translations, "tr");
            var pStocks = stockRows.Where(s => s.ProductId == p.Id).ToList();
            var available = pStocks.Sum(s => Math.Max(0, s.QuantityOnHand - s.QuantityReserved));
            var reserved = pStocks.Sum(s => s.QuantityReserved);
            var primaryImg = p.Images.OrderByDescending(i => i.IsPrimary).ThenBy(i => i.SortOrder).FirstOrDefault();

            return new AdminProductListItemDto(
                p.Id,
                tr?.Name ?? "-",
                tr?.Slug ?? "-",
                p.ProductType,
                p.PreOrderEnabled,
                p.BasePrice,
                p.Currency,
                p.IsActive,
                p.SortOrder,
                p.CategoryId,
                catTr?.Name ?? "-",
                available,
                reserved,
                p.Variants.Count,
                primaryImg is not null ? _imageStorage.GetUrl(primaryImg.StorageKey, ImageSize.Small) : null);
        }).ToList();

        return new PagedResult<AdminProductListItemDto>(items, total, page, pageSize);
    }

    public async Task<AdminProductDetailDto?> GetAdminProductByIdAsync(Guid id, CancellationToken ct = default)
    {
        var product = await _db.Products.AsNoTracking()
            .Include(p => p.Translations)
            .Include(p => p.Variants)
            .Include(p => p.Images)
            .Include(p => p.ProductTags)
            .Include(p => p.CollectionProducts)
            .FirstOrDefaultAsync(p => p.Id == id, ct);

        if (product is null) return null;

        var stockItems = await _db.StockItems.AsNoTracking()
            .Where(s => s.ProductId == id)
            .ToListAsync(ct);

        var baseStock = stockItems.FirstOrDefault(s => s.ProductVariantId == null);

        var variants = product.Variants
            .OrderBy(v => v.SortOrder)
            .Select(v =>
            {
                var vStock = stockItems.FirstOrDefault(s => s.ProductVariantId == v.Id);
                var avail = vStock is not null ? Math.Max(0, vStock.QuantityOnHand - vStock.QuantityReserved) : 0;
                return new ProductVariantDto(v.Id, v.Sku, v.OptionName, v.OptionValue, v.Price, v.Currency, avail, v.IsActive, v.SortOrder);
            }).ToList();

        var images = product.Images
            .OrderBy(i => i.SortOrder)
            .Select(i => new AdminProductImageDto(
                i.Id,
                i.StorageKey,
                _imageStorage.GetUrl(i.StorageKey, ImageSize.Small),
                _imageStorage.GetUrl(i.StorageKey, ImageSize.Medium),
                i.Width,
                i.Height,
                i.AltTextTr,
                i.AltTextEn,
                i.SortOrder,
                i.IsPrimary,
                i.ProductVariantId))
            .ToList();

        return new AdminProductDetailDto(
            product.Id,
            product.CategoryId,
            product.ProductType,
            product.PreOrderEnabled,
            product.EstimatedProductionDays,
            product.BasePrice,
            product.Currency,
            product.SortOrder,
            product.IsActive,
            baseStock?.QuantityOnHand ?? 0,
            baseStock?.QuantityReserved ?? 0,
            product.Translations.Select(t => new TranslationInputDto(t.Locale, t.Name, t.Slug, t.Description, t.MetaTitle, t.MetaDescription)).ToList(),
            product.ProductTags.Select(pt => pt.TagId).ToList(),
            product.CollectionProducts.Select(cp => cp.CollectionId).ToList(),
            variants,
            images);
    }

    public async Task<AdminProductImageDto> UpdateProductImageAsync(
        Guid productId,
        Guid imageId,
        UpdateProductImageRequest request,
        CancellationToken ct = default)
    {
        var images = await _db.ProductImages
            .Where(i => i.ProductId == productId)
            .ToListAsync(ct);

        var target = images.FirstOrDefault(i => i.Id == imageId)
            ?? throw new KeyNotFoundException("Görsel bulunamadı.");

        if (request.IsPrimary)
        {
            foreach (var img in images.Where(i => i.Id != imageId && i.IsPrimary))
            {
                img.IsPrimary = false;
            }
        }

        target.AltTextTr = request.AltTextTr;
        target.AltTextEn = request.AltTextEn;
        target.SortOrder = request.SortOrder;
        target.IsPrimary = request.IsPrimary;
        target.ProductVariantId = request.ProductVariantId;

        await _db.SaveChangesAsync(ct);
        await InvalidateCatalogCacheAsync(ct);

        return new AdminProductImageDto(
            target.Id,
            target.StorageKey,
            _imageStorage.GetUrl(target.StorageKey, ImageSize.Small),
            _imageStorage.GetUrl(target.StorageKey, ImageSize.Medium),
            target.Width,
            target.Height,
            target.AltTextTr,
            target.AltTextEn,
            target.SortOrder,
            target.IsPrimary,
            target.ProductVariantId);
    }

    public async Task ReorderProductImagesAsync(Guid productId, IReadOnlyList<Guid> imageIds, CancellationToken ct = default)
    {
        var images = await _db.ProductImages
            .Where(i => i.ProductId == productId)
            .ToListAsync(ct);

        for (var idx = 0; idx < imageIds.Count; idx++)
        {
            var img = images.FirstOrDefault(i => i.Id == imageIds[idx]);
            if (img is not null)
            {
                img.SortOrder = idx;
            }
        }

        await _db.SaveChangesAsync(ct);
        await InvalidateCatalogCacheAsync(ct);
    }

    public async Task<PagedResult<AdminCategoryDto>> GetAdminCategoriesAsync(
        string? search,
        bool? isActive,
        int page = 1,
        int pageSize = 20,
        CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var q = _db.Categories.AsNoTracking()
            .Include(c => c.Translations)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            q = q.Where(c => c.Translations.Any(t => t.Name.ToLower().Contains(term) || t.Slug.ToLower().Contains(term)));
        }

        if (isActive.HasValue)
        {
            q = q.Where(c => c.IsActive == isActive.Value);
        }

        q = q.OrderBy(c => c.SortOrder).ThenBy(c => c.CreatedAt);
        var total = await q.CountAsync(ct);
        var categories = await q.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);

        var catIds = categories.Select(c => c.Id).ToList();
        var counts = await _db.Products.AsNoTracking()
            .Where(p => catIds.Contains(p.CategoryId))
            .GroupBy(p => p.CategoryId)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count, ct);

        var items = categories.Select(c => new AdminCategoryDto(
            c.Id,
            c.ParentCategoryId,
            c.ImageStorageKey,
            c.SortOrder,
            c.IsActive,
            counts.GetValueOrDefault(c.Id, 0),
            c.Translations.Select(t => new TranslationInputDto(t.Locale, t.Name, t.Slug, t.Description, t.MetaTitle, t.MetaDescription)).ToList()
        )).ToList();

        return new PagedResult<AdminCategoryDto>(items, total, page, pageSize);
    }

    public async Task<AdminCategoryDto?> GetAdminCategoryByIdAsync(Guid id, CancellationToken ct = default)
    {
        var c = await _db.Categories.AsNoTracking()
            .Include(x => x.Translations)
            .FirstOrDefaultAsync(x => x.Id == id, ct);

        if (c is null) return null;

        var count = await _db.Products.AsNoTracking().CountAsync(p => p.CategoryId == id, ct);
        return new AdminCategoryDto(
            c.Id,
            c.ParentCategoryId,
            c.ImageStorageKey,
            c.SortOrder,
            c.IsActive,
            count,
            c.Translations.Select(t => new TranslationInputDto(t.Locale, t.Name, t.Slug, t.Description, t.MetaTitle, t.MetaDescription)).ToList());
    }

    public async Task<PagedResult<AdminCollectionDto>> GetAdminCollectionsAsync(
        string? search,
        bool? isActive,
        int page = 1,
        int pageSize = 20,
        CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var q = _db.Collections.AsNoTracking()
            .Include(c => c.Translations)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            q = q.Where(c => c.Slug.ToLower().Contains(term) || c.Translations.Any(t => t.Name.ToLower().Contains(term)));
        }

        if (isActive.HasValue)
        {
            q = q.Where(c => c.IsActive == isActive.Value);
        }

        q = q.OrderBy(c => c.SortOrder).ThenBy(c => c.CreatedAt);
        var total = await q.CountAsync(ct);
        var collections = await q.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);

        var colIds = collections.Select(c => c.Id).ToList();
        var counts = await _db.CollectionProducts.AsNoTracking()
            .Where(cp => colIds.Contains(cp.CollectionId))
            .GroupBy(cp => cp.CollectionId)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count, ct);

        var items = collections.Select(c => new AdminCollectionDto(
            c.Id,
            c.Slug,
            c.SortOrder,
            c.IsActive,
            counts.GetValueOrDefault(c.Id, 0),
            c.Translations.Select(t => new CollectionTranslationInputDto(t.Locale, t.Name, t.Description)).ToList()
        )).ToList();

        return new PagedResult<AdminCollectionDto>(items, total, page, pageSize);
    }

    public async Task<AdminCollectionDto?> GetAdminCollectionByIdAsync(Guid id, CancellationToken ct = default)
    {
        var c = await _db.Collections.AsNoTracking()
            .Include(x => x.Translations)
            .FirstOrDefaultAsync(x => x.Id == id, ct);

        if (c is null) return null;

        var count = await _db.CollectionProducts.AsNoTracking().CountAsync(cp => cp.CollectionId == id, ct);
        return new AdminCollectionDto(
            c.Id,
            c.Slug,
            c.SortOrder,
            c.IsActive,
            count,
            c.Translations.Select(t => new CollectionTranslationInputDto(t.Locale, t.Name, t.Description)).ToList());
    }

    public async Task<Guid> CreateCollectionAsync(UpsertCollectionRequest request, CancellationToken ct = default)
    {
        var collection = new Collection
        {
            Slug = request.Slug.Trim().ToLowerInvariant(),
            SortOrder = request.SortOrder,
            IsActive = request.IsActive,
            Translations = request.Translations.Select(t => new CollectionTranslation
            {
                Locale = t.Locale.ToLowerInvariant(),
                Name = t.Name.Trim(),
                Description = t.Description
            }).ToList()
        };

        _db.Collections.Add(collection);
        await _db.SaveChangesAsync(ct);
        await InvalidateCatalogCacheAsync(ct);
        return collection.Id;
    }

    public async Task UpdateCollectionAsync(Guid id, UpsertCollectionRequest request, CancellationToken ct = default)
    {
        var collection = await _db.Collections
            .Include(c => c.Translations)
            .FirstOrDefaultAsync(c => c.Id == id, ct)
            ?? throw new KeyNotFoundException("Koleksiyon bulunamadı.");

        collection.Slug = request.Slug.Trim().ToLowerInvariant();
        collection.SortOrder = request.SortOrder;
        collection.IsActive = request.IsActive;

        foreach (var t in request.Translations)
        {
            var locale = t.Locale.ToLowerInvariant();
            var existing = collection.Translations.FirstOrDefault(x => x.Locale == locale);
            if (existing is null)
            {
                collection.Translations.Add(new CollectionTranslation
                {
                    Locale = locale,
                    Name = t.Name.Trim(),
                    Description = t.Description
                });
            }
            else
            {
                existing.Name = t.Name.Trim();
                existing.Description = t.Description;
            }
        }

        await _db.SaveChangesAsync(ct);
        await InvalidateCatalogCacheAsync(ct);
    }

    public async Task DeleteCollectionAsync(Guid id, CancellationToken ct = default)
    {
        var collection = await _db.Collections.FindAsync([id], ct)
            ?? throw new KeyNotFoundException("Koleksiyon bulunamadı.");
        collection.IsDeleted = true;
        collection.IsActive = false;
        await _db.SaveChangesAsync(ct);
        await InvalidateCatalogCacheAsync(ct);
    }

    public async Task<IReadOnlyList<TagDto>> GetTagsAsync(CancellationToken ct = default)
    {
        return await _db.Tags.AsNoTracking()
            .OrderBy(t => t.Name)
            .Select(t => new TagDto(t.Id, t.Name, t.Slug))
            .ToListAsync(ct);
    }

    public async Task<PagedResult<AdminStockItemDto>> GetAdminStockAsync(
        string? search,
        bool lowStockOnly = false,
        int page = 1,
        int pageSize = 20,
        CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var q = from s in _db.StockItems.AsNoTracking()
                join p in _db.Products.AsNoTracking() on s.ProductId equals p.Id
                select new
                {
                    s.Id,
                    ProductId = p.Id,
                    s.ProductVariantId,
                    ProductNameTr = p.Translations.Where(t => t.Locale == "tr").Select(t => t.Name).FirstOrDefault()
                                    ?? p.Translations.Select(t => t.Name).FirstOrDefault() ?? "-",
                    VariantLabel = s.ProductVariantId.HasValue
                        ? _db.ProductVariants.Where(v => v.Id == s.ProductVariantId.Value).Select(v => v.OptionName + ": " + v.OptionValue).FirstOrDefault()
                        : null,
                    Sku = s.ProductVariantId.HasValue
                        ? _db.ProductVariants.Where(v => v.Id == s.ProductVariantId.Value).Select(v => v.Sku).FirstOrDefault()
                        : null,
                    p.ProductType,
                    s.QuantityOnHand,
                    s.QuantityReserved
                };

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            q = q.Where(x => x.ProductNameTr.ToLower().Contains(term) || (x.Sku != null && x.Sku.ToLower().Contains(term)));
        }

        if (lowStockOnly)
        {
            q = q.Where(x => (x.QuantityOnHand - x.QuantityReserved) <= 3);
        }

        var total = await q.CountAsync(ct);
        var rows = await q
            .OrderBy(x => x.QuantityOnHand - x.QuantityReserved)
            .ThenBy(x => x.ProductNameTr)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        var items = rows.Select(x => new AdminStockItemDto(
            x.Id,
            x.ProductId,
            x.ProductVariantId,
            x.ProductNameTr,
            x.VariantLabel,
            x.Sku,
            x.ProductType,
            x.QuantityOnHand,
            x.QuantityReserved,
            Math.Max(0, x.QuantityOnHand - x.QuantityReserved))).ToList();

        return new PagedResult<AdminStockItemDto>(items, total, page, pageSize);
    }

    public async Task<PagedResult<StockMovementDto>> GetStockMovementsAsync(
        Guid? productId,
        Guid? productVariantId,
        int page = 1,
        int pageSize = 20,
        CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var q = _db.StockMovements.AsNoTracking().AsQueryable();

        if (productId.HasValue)
        {
            var stockIds = _db.StockItems.AsNoTracking()
                .Where(s => s.ProductId == productId.Value && (!productVariantId.HasValue || s.ProductVariantId == productVariantId.Value))
                .Select(s => s.Id);
            q = q.Where(m => stockIds.Contains(m.StockItemId));
        }

        var total = await q.CountAsync(ct);
        var items = await q
            .OrderByDescending(m => m.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(m => new StockMovementDto(
                m.Id,
                m.StockItemId,
                m.MovementType.ToString(),
                m.Quantity,
                m.ReferenceType,
                m.Note,
                m.ActorId,
                m.CreatedAt))
            .ToListAsync(ct);

        return new PagedResult<StockMovementDto>(items, total, page, pageSize);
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
