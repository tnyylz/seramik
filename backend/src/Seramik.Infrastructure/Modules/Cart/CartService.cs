using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Seramik.Application.Common.Interfaces;
using Seramik.Application.Modules.Cart;
using Seramik.Domain.Modules.Cart;
using Seramik.Domain.Modules.Catalog;
using Seramik.Domain.Modules.Inventory;
using Seramik.Infrastructure.Persistence;
using CartEntity = Seramik.Domain.Modules.Cart.Cart;

namespace Seramik.Infrastructure.Modules.Cart;

public sealed class CartService : ICartService
{
    private readonly AppDbContext _db;
    private readonly IImageStorage _imageStorage;

    public CartService(AppDbContext db, IImageStorage imageStorage)
    {
        _db = db;
        _imageStorage = imageStorage;
    }

    public async Task<CartDto> GetCartAsync(Guid? userId, string? guestToken, string locale = "tr", CancellationToken ct = default)
    {
        var cart = await FindOrCreateCartAsync(userId, guestToken, createIfMissing: false, ct);
        if (cart is null)
        {
            var (flatRate, threshold) = await GetShippingSettingsAsync(ct);
            return new CartDto(Guid.Empty, Array.Empty<CartItemDto>(), 0m, 0m, threshold, 0m, "TRY", null);
        }

        return await BuildCartDtoAsync(cart, locale, ct);
    }

    public async Task<CartDto> AddItemAsync(
        Guid? userId,
        string? guestToken,
        AddCartItemRequest request,
        string locale = "tr",
        CancellationToken ct = default)
    {
        var product = await _db.Products
            .Include(p => p.Variants)
            .FirstOrDefaultAsync(p => p.Id == request.ProductId && p.IsActive, ct)
            ?? throw new KeyNotFoundException("Ürün bulunamadı.");

        ProductVariant? variant = null;
        if (request.ProductVariantId.HasValue)
        {
            variant = product.Variants.FirstOrDefault(v => v.Id == request.ProductVariantId.Value && v.IsActive)
                ?? throw new KeyNotFoundException("Ürün varyasyonu bulunamadı.");
        }
        else if (product.Variants.Any(v => v.IsActive))
        {
            throw new InvalidOperationException("Bu ürün için varyasyon seçmelisiniz.");
        }

        var unitPrice = variant?.Price ?? product.BasePrice;
        var timeoutMinutes = await GetIntSettingAsync("ReservationTimeoutMinutes", 15, ct);
        var now = DateTimeOffset.UtcNow;
        var expiresAt = now.AddMinutes(timeoutMinutes);

        await using var tx = await _db.Database.BeginTransactionAsync(ct);

        var cart = await FindOrCreateCartAsync(userId, guestToken, createIfMissing: true, ct);
        cart!.ExpiresAt = now.AddDays(7);

        var existingItem = cart.Items.FirstOrDefault(i =>
            i.ProductId == request.ProductId && i.ProductVariantId == request.ProductVariantId);

        if (product.ProductType == ProductType.Unique)
        {
            if (request.Quantity > 1 || existingItem is not null)
            {
                throw new InvalidOperationException("Tek seferlik parça sepette en fazla 1 adet bulunabilir.");
            }
        }

        var targetQty = existingItem is null ? request.Quantity : existingItem.Quantity + request.Quantity;

        if (!product.PreOrderEnabled)
        {
            var stockItem = await _db.StockItems.FirstOrDefaultAsync(
                s => s.ProductId == product.Id && s.ProductVariantId == request.ProductVariantId,
                ct) ?? throw new InvalidOperationException("Ürün stok kaydı bulunamadı.");

            await ExpireStaleReservationsForStockItemAsync(stockItem, now, ct);

            var rows = await _db.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE stock_items SET quantity_reserved = quantity_reserved + {request.Quantity}, updated_at = {now} WHERE id = {stockItem.Id} AND quantity_on_hand - quantity_reserved >= {request.Quantity}",
                ct);

            if (rows == 0)
            {
                throw new InvalidOperationException("Stok yetersiz.");
            }

            if (product.ProductType == ProductType.Unique)
            {
                _db.StockReservations.Add(new StockReservation
                {
                    StockItemId = stockItem.Id,
                    CartId = cart.Id,
                    Quantity = 1,
                    IsExclusive = true,
                    Status = StockReservationStatus.Active,
                    ExpiresAt = expiresAt
                });
            }
            else
            {
                var existingRes = await _db.StockReservations.FirstOrDefaultAsync(
                    r => r.CartId == cart.Id &&
                         r.StockItemId == stockItem.Id &&
                         r.Status == StockReservationStatus.Active,
                    ct);

                if (existingRes is not null)
                {
                    existingRes.Quantity += request.Quantity;
                    existingRes.ExpiresAt = expiresAt;
                }
                else
                {
                    _db.StockReservations.Add(new StockReservation
                    {
                        StockItemId = stockItem.Id,
                        CartId = cart.Id,
                        Quantity = request.Quantity,
                        IsExclusive = false,
                        Status = StockReservationStatus.Active,
                        ExpiresAt = expiresAt
                    });
                }
            }

            _db.StockMovements.Add(new StockMovement
            {
                StockItemId = stockItem.Id,
                MovementType = StockMovementType.Reserved,
                Quantity = request.Quantity,
                ReferenceId = cart.Id,
                ReferenceType = "Cart",
                Note = "Sepete ekleme rezervasyonu"
            });
        }

        if (existingItem is null)
        {
            _db.CartItems.Add(new CartItem
            {
                CartId = cart.Id,
                ProductId = product.Id,
                ProductVariantId = request.ProductVariantId,
                Quantity = targetQty,
                UnitPriceSnapshot = unitPrice,
                Currency = product.Currency
            });
        }
        else
        {
            existingItem.Quantity = targetQty;
        }

        await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return await BuildCartDtoAsync(cart, locale, ct);
    }

    public async Task<CartDto> UpdateItemQuantityAsync(
        Guid? userId,
        string? guestToken,
        Guid cartItemId,
        int quantity,
        string locale = "tr",
        CancellationToken ct = default)
    {
        var cart = await FindOrCreateCartAsync(userId, guestToken, createIfMissing: false, ct)
            ?? throw new KeyNotFoundException("Sepet bulunamadı.");

        var item = cart.Items.FirstOrDefault(i => i.Id == cartItemId)
            ?? throw new KeyNotFoundException("Sepet kalemi bulunamadı.");

        var product = await _db.Products.FirstOrDefaultAsync(p => p.Id == item.ProductId, ct)
            ?? throw new KeyNotFoundException("Ürün bulunamadı.");

        if (product.ProductType == ProductType.Unique && quantity > 1)
        {
            throw new InvalidOperationException("Tek seferlik parça sepette en fazla 1 adet bulunabilir.");
        }

        var delta = quantity - item.Quantity;
        if (delta == 0)
        {
            return await BuildCartDtoAsync(cart, locale, ct);
        }

        var now = DateTimeOffset.UtcNow;
        var timeoutMinutes = await GetIntSettingAsync("ReservationTimeoutMinutes", 15, ct);
        var expiresAt = now.AddMinutes(timeoutMinutes);

        await using var tx = await _db.Database.BeginTransactionAsync(ct);

        if (!product.PreOrderEnabled)
        {
            var stockItem = await _db.StockItems.FirstOrDefaultAsync(
                s => s.ProductId == item.ProductId && s.ProductVariantId == item.ProductVariantId,
                ct) ?? throw new InvalidOperationException("Stok kaydı bulunamadı.");

            await ExpireStaleReservationsForStockItemAsync(stockItem, now, ct);

            if (delta > 0)
            {
                var rows = await _db.Database.ExecuteSqlInterpolatedAsync(
                    $"UPDATE stock_items SET quantity_reserved = quantity_reserved + {delta}, updated_at = {now} WHERE id = {stockItem.Id} AND quantity_on_hand - quantity_reserved >= {delta}",
                    ct);
                if (rows == 0)
                {
                    throw new InvalidOperationException("Stok yetersiz.");
                }

                var activeRes = await _db.StockReservations.FirstOrDefaultAsync(
                    r => r.CartId == cart.Id && r.StockItemId == stockItem.Id && r.Status == StockReservationStatus.Active,
                    ct);
                if (activeRes is not null)
                {
                    activeRes.Quantity += delta;
                    activeRes.ExpiresAt = expiresAt;
                }
                else
                {
                    _db.StockReservations.Add(new StockReservation
                    {
                        StockItemId = stockItem.Id,
                        CartId = cart.Id,
                        Quantity = quantity,
                        IsExclusive = product.ProductType == ProductType.Unique,
                        Status = StockReservationStatus.Active,
                        ExpiresAt = expiresAt
                    });
                }

                _db.StockMovements.Add(new StockMovement
                {
                    StockItemId = stockItem.Id,
                    MovementType = StockMovementType.Reserved,
                    Quantity = delta,
                    ReferenceId = cart.Id,
                    ReferenceType = "Cart"
                });
            }
            else
            {
                var releaseQty = Math.Abs(delta);
                await _db.Database.ExecuteSqlInterpolatedAsync(
                    $"UPDATE stock_items SET quantity_reserved = GREATEST(0, quantity_reserved - {releaseQty}), updated_at = {now} WHERE id = {stockItem.Id}",
                    ct);

                var activeRes = await _db.StockReservations.FirstOrDefaultAsync(
                    r => r.CartId == cart.Id && r.StockItemId == stockItem.Id && r.Status == StockReservationStatus.Active,
                    ct);
                if (activeRes is not null)
                {
                    activeRes.Quantity = Math.Max(0, activeRes.Quantity - releaseQty);
                    if (activeRes.Quantity == 0)
                    {
                        activeRes.Status = StockReservationStatus.Released;
                    }
                }

                _db.StockMovements.Add(new StockMovement
                {
                    StockItemId = stockItem.Id,
                    MovementType = StockMovementType.Released,
                    Quantity = releaseQty,
                    ReferenceId = cart.Id,
                    ReferenceType = "Cart"
                });
            }
        }

        item.Quantity = quantity;
        await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return await BuildCartDtoAsync(cart, locale, ct);
    }

    public async Task<CartDto> RemoveItemAsync(
        Guid? userId,
        string? guestToken,
        Guid cartItemId,
        string locale = "tr",
        CancellationToken ct = default)
    {
        var cart = await FindOrCreateCartAsync(userId, guestToken, createIfMissing: false, ct)
            ?? throw new KeyNotFoundException("Sepet bulunamadı.");

        var item = cart.Items.FirstOrDefault(i => i.Id == cartItemId)
            ?? throw new KeyNotFoundException("Sepet kalemi bulunamadı.");

        var now = DateTimeOffset.UtcNow;
        await using var tx = await _db.Database.BeginTransactionAsync(ct);

        var stockItem = await _db.StockItems.FirstOrDefaultAsync(
            s => s.ProductId == item.ProductId && s.ProductVariantId == item.ProductVariantId,
            ct);

        if (stockItem is not null)
        {
            var activeRes = await _db.StockReservations
                .Where(r => r.CartId == cart.Id && r.StockItemId == stockItem.Id && r.Status == StockReservationStatus.Active)
                .ToListAsync(ct);

            var releaseQty = activeRes.Sum(r => r.Quantity);
            foreach (var r in activeRes)
            {
                r.Status = StockReservationStatus.Released;
            }

            if (releaseQty > 0)
            {
                await _db.Database.ExecuteSqlInterpolatedAsync(
                    $"UPDATE stock_items SET quantity_reserved = GREATEST(0, quantity_reserved - {releaseQty}), updated_at = {now} WHERE id = {stockItem.Id}",
                    ct);

                _db.StockMovements.Add(new StockMovement
                {
                    StockItemId = stockItem.Id,
                    MovementType = StockMovementType.Released,
                    Quantity = releaseQty,
                    ReferenceId = cart.Id,
                    ReferenceType = "Cart"
                });
            }
        }

        _db.CartItems.Remove(item);
        await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        cart.Items.Remove(item);
        return await BuildCartDtoAsync(cart, locale, ct);
    }

    public async Task MergeGuestCartAsync(string guestToken, Guid userId, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(guestToken))
        {
            return;
        }

        var guestCart = await _db.Carts
            .Include(c => c.Items)
            .FirstOrDefaultAsync(c => c.GuestToken == guestToken, ct);

        if (guestCart is null)
        {
            return;
        }

        var userCart = await _db.Carts
            .Include(c => c.Items)
            .FirstOrDefaultAsync(c => c.UserId == userId, ct);

        if (userCart is null)
        {
            guestCart.UserId = userId;
            guestCart.GuestToken = null;
            await _db.SaveChangesAsync(ct);
            return;
        }

        await using var tx = await _db.Database.BeginTransactionAsync(ct);

        foreach (var gItem in guestCart.Items.ToList())
        {
            var existing = userCart.Items.FirstOrDefault(u =>
                u.ProductId == gItem.ProductId && u.ProductVariantId == gItem.ProductVariantId);

            if (existing is not null)
            {
                var product = await _db.Products.AsNoTracking().FirstOrDefaultAsync(p => p.Id == gItem.ProductId, ct);
                if (product?.ProductType != ProductType.Unique)
                {
                    existing.Quantity += gItem.Quantity;
                }
            }
            else
            {
                _db.CartItems.Add(new CartItem
                {
                    CartId = userCart.Id,
                    ProductId = gItem.ProductId,
                    ProductVariantId = gItem.ProductVariantId,
                    Quantity = gItem.Quantity,
                    UnitPriceSnapshot = gItem.UnitPriceSnapshot,
                    Currency = gItem.Currency
                });
            }
        }

        // Misafir rezervasyonlarını üye sepetine devret
        var guestRes = await _db.StockReservations
            .Where(r => r.CartId == guestCart.Id && r.Status == StockReservationStatus.Active)
            .ToListAsync(ct);

        foreach (var res in guestRes)
        {
            res.CartId = userCart.Id;
        }

        _db.Carts.Remove(guestCart);
        await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    // --- Helpers ---

    private async Task<CartEntity?> FindOrCreateCartAsync(
        Guid? userId,
        string? guestToken,
        bool createIfMissing,
        CancellationToken ct)
    {
        CartEntity? cart = null;
        if (userId.HasValue)
        {
            cart = await _db.Carts
                .Include(c => c.Items)
                .FirstOrDefaultAsync(c => c.UserId == userId.Value, ct);
        }
        else if (!string.IsNullOrWhiteSpace(guestToken))
        {
            cart = await _db.Carts
                .Include(c => c.Items)
                .FirstOrDefaultAsync(c => c.GuestToken == guestToken, ct);
        }

        if (cart is null && createIfMissing)
        {
            cart = new CartEntity
            {
                UserId = userId,
                GuestToken = userId.HasValue ? null : guestToken,
                ExpiresAt = DateTimeOffset.UtcNow.AddDays(7)
            };
            _db.Carts.Add(cart);
            await _db.SaveChangesAsync(ct);
        }

        return cart;
    }

    private async Task ExpireStaleReservationsForStockItemAsync(StockItem stockItem, DateTimeOffset now, CancellationToken ct)
    {
        var stale = await _db.StockReservations
            .Where(r => r.StockItemId == stockItem.Id &&
                        r.Status == StockReservationStatus.Active &&
                        r.ExpiresAt < now)
            .ToListAsync(ct);

        if (stale.Count == 0)
        {
            return;
        }

        var releaseQty = stale.Sum(r => r.Quantity);
        foreach (var r in stale)
        {
            r.Status = StockReservationStatus.Expired;
        }

        if (releaseQty > 0)
        {
            await _db.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE stock_items SET quantity_reserved = GREATEST(0, quantity_reserved - {releaseQty}), updated_at = {now} WHERE id = {stockItem.Id}",
                ct);

            _db.StockMovements.Add(new StockMovement
            {
                StockItemId = stockItem.Id,
                MovementType = StockMovementType.Released,
                Quantity = releaseQty,
                ReferenceType = "ReservationExpired",
                Note = "Süresi dolan rezervasyon otomatik serbest bırakıldı"
            });
        }
    }

    private async Task<CartDto> BuildCartDtoAsync(CartEntity cart, string locale, CancellationToken ct)
    {
        var normalizedLocale = locale == "en" ? "en" : "tr";
        var itemList = cart.Items.ToList();
        if (itemList.Count == 0)
        {
            var (_, thresholdEmpty) = await GetShippingSettingsAsync(ct);
            return new CartDto(cart.Id, Array.Empty<CartItemDto>(), 0m, 0m, thresholdEmpty, 0m, "TRY", null);
        }

        var productIds = itemList.Select(i => i.ProductId).Distinct().ToList();
        var products = await _db.Products
            .AsNoTracking()
            .Where(p => productIds.Contains(p.Id))
            .Include(p => p.Translations)
            .Include(p => p.Variants)
            .Include(p => p.Images)
            .ToDictionaryAsync(p => p.Id, ct);

        var activeReservations = await _db.StockReservations
            .AsNoTracking()
            .Where(r => r.CartId == cart.Id && r.Status == StockReservationStatus.Active)
            .Join(_db.StockItems.AsNoTracking(),
                r => r.StockItemId,
                s => s.Id,
                (r, s) => new { s.ProductId, s.ProductVariantId, r.ExpiresAt })
            .ToListAsync(ct);

        var dtos = new List<CartItemDto>();
        foreach (var item in itemList)
        {
            if (!products.TryGetValue(item.ProductId, out var product))
            {
                continue;
            }

            var tr = (normalizedLocale == "en"
                ? product.Translations.FirstOrDefault(t => t.Locale == "en" && !string.IsNullOrWhiteSpace(t.Name))
                : null) ?? product.Translations.FirstOrDefault(t => t.Locale == "tr") ?? product.Translations.FirstOrDefault();

            var variant = item.ProductVariantId.HasValue
                ? product.Variants.FirstOrDefault(v => v.Id == item.ProductVariantId.Value)
                : null;

            var currentPrice = variant?.Price ?? product.BasePrice;
            var primaryImg = product.Images.OrderByDescending(i => i.IsPrimary).ThenBy(i => i.SortOrder).FirstOrDefault();
            var resExp = activeReservations
                .FirstOrDefault(r => r.ProductId == item.ProductId && r.ProductVariantId == item.ProductVariantId)
                ?.ExpiresAt;

            dtos.Add(new CartItemDto(
                item.Id,
                item.ProductId,
                item.ProductVariantId,
                tr?.Name ?? string.Empty,
                tr?.Slug ?? string.Empty,
                variant is null ? null : $"{variant.OptionName}: {variant.OptionValue}",
                primaryImg is null ? null : _imageStorage.GetUrl(primaryImg.StorageKey, ImageSize.Small),
                product.ProductType,
                product.PreOrderEnabled,
                product.EstimatedProductionDays,
                item.Quantity,
                item.UnitPriceSnapshot,
                currentPrice,
                currentPrice != item.UnitPriceSnapshot,
                item.Currency,
                resExp));
        }

        var subtotal = dtos.Sum(d => d.CurrentUnitPrice * d.Quantity);
        var (flatRate, threshold) = await GetShippingSettingsAsync(ct);
        var shipping = subtotal == 0m || subtotal >= threshold ? 0m : flatRate;
        var earliestExp = dtos.Where(d => d.ReservationExpiresAt.HasValue)
            .Select(d => d.ReservationExpiresAt)
            .OrderBy(d => d)
            .FirstOrDefault();

        return new CartDto(
            cart.Id,
            dtos,
            subtotal,
            shipping,
            threshold,
            subtotal + shipping,
            "TRY",
            earliestExp);
    }

    private async Task<int> GetIntSettingAsync(string key, int fallback, CancellationToken ct)
    {
        var val = await _db.SiteSettings.AsNoTracking()
            .Where(s => s.Key == key)
            .Select(s => s.Value)
            .FirstOrDefaultAsync(ct);
        return int.TryParse(val, out var parsed) && parsed > 0 ? parsed : fallback;
    }

    private async Task<(decimal flatRate, decimal threshold)> GetShippingSettingsAsync(CancellationToken ct)
    {
        var settings = await _db.SiteSettings.AsNoTracking()
            .Where(s => s.Key == "ShippingFlatRate" || s.Key == "FreeShippingThreshold")
            .ToDictionaryAsync(s => s.Key, s => s.Value, ct);

        var flatRate = settings.TryGetValue("ShippingFlatRate", out var f) &&
                       decimal.TryParse(f, NumberStyles.Any, CultureInfo.InvariantCulture, out var parsedFlat)
            ? parsedFlat
            : 85.00m;

        var threshold = settings.TryGetValue("FreeShippingThreshold", out var t) &&
                        decimal.TryParse(t, NumberStyles.Any, CultureInfo.InvariantCulture, out var parsedThreshold)
            ? parsedThreshold
            : 1500.00m;

        return (flatRate, threshold);
    }
}
