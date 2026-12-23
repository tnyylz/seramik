using Microsoft.EntityFrameworkCore;
using Seramik.Application.Common.Interfaces;
using Seramik.Application.Modules.Admin;
using Seramik.Domain.Modules.Bookings;
using Seramik.Domain.Modules.CustomOrders;
using Seramik.Domain.Modules.Orders;
using Seramik.Domain.Modules.Payments;
using Seramik.Domain.Modules.Reviews;

namespace Seramik.Infrastructure.Modules.Admin;

public sealed class AdminDashboardService : IAdminDashboardService
{
    private const int LowStockThreshold = 3;
    private readonly IAppDbContext _db;

    public AdminDashboardService(IAppDbContext db)
    {
        _db = db;
    }

    public async Task<AdminDashboardDto> GetDashboardAsync(CancellationToken ct = default)
    {
        var now = DateTimeOffset.UtcNow;
        var todayStart = new DateTimeOffset(now.UtcDateTime.Date, TimeSpan.Zero);
        var weekStart = todayStart.AddDays(-6);
        var nextWeekEnd = now.AddDays(7);

        var excludedStatuses = new[] { OrderStatus.PendingPayment, OrderStatus.PaymentFailed, OrderStatus.Cancelled };

        var weekOrders = await _db.Orders.AsNoTracking()
            .Where(o => o.CreatedAt >= weekStart && !excludedStatuses.Contains(o.Status))
            .Select(o => new { o.CreatedAt, o.TotalAmount })
            .ToListAsync(ct);

        var todayOrderCount = weekOrders.Count(o => o.CreatedAt >= todayStart);
        var todayRevenue = weekOrders.Where(o => o.CreatedAt >= todayStart).Sum(o => o.TotalAmount);
        var weekOrderCount = weekOrders.Count;
        var weekRevenue = weekOrders.Sum(o => o.TotalAmount);

        var pendingPaymentsCount = await _db.Payments.AsNoTracking()
            .CountAsync(p => p.Status == PaymentStatus.Pending || p.Status == PaymentStatus.Authorized, ct);

        var pendingReviewsCount = await _db.Reviews.AsNoTracking()
            .CountAsync(r => r.Status == ReviewStatus.Pending, ct);

        var pendingCustomOrdersCount = await _db.CustomOrderRequests.AsNoTracking()
            .CountAsync(c => c.Status == CustomOrderStatus.PendingReview || c.Status == CustomOrderStatus.UnderReview, ct);

        var pendingBookingsCount = await _db.Bookings.AsNoTracking()
            .CountAsync(b => b.Status == BookingStatus.PendingApproval || b.Status == BookingStatus.PendingPayment, ct);

        var lowStockQuery = from s in _db.StockItems.AsNoTracking()
                            join p in _db.Products.AsNoTracking() on s.ProductId equals p.Id
                            where p.IsActive && (s.QuantityOnHand - s.QuantityReserved) <= LowStockThreshold
                            orderby (s.QuantityOnHand - s.QuantityReserved) ascending
                            select new
                            {
                                ProductId = p.Id,
                                s.ProductVariantId,
                                ProductName = p.Translations
                                    .Where(t => t.Locale == "tr")
                                    .Select(t => t.Name)
                                    .FirstOrDefault() ?? p.Translations.Select(t => t.Name).FirstOrDefault() ?? "-",
                                VariantLabel = s.ProductVariantId.HasValue
                                    ? _db.ProductVariants.Where(v => v.Id == s.ProductVariantId.Value)
                                        .Select(v => v.OptionName + ": " + v.OptionValue)
                                        .FirstOrDefault()
                                    : null,
                                Sku = s.ProductVariantId.HasValue
                                    ? _db.ProductVariants.Where(v => v.Id == s.ProductVariantId.Value)
                                        .Select(v => v.Sku)
                                        .FirstOrDefault()
                                    : null,
                                s.QuantityOnHand,
                                s.QuantityReserved,
                                AvailableQuantity = s.QuantityOnHand - s.QuantityReserved
                            };

        var lowStockCount = await lowStockQuery.CountAsync(ct);
        var lowStockItems = await lowStockQuery
            .Take(10)
            .Select(x => new LowStockAlertDto(
                x.ProductId,
                x.ProductVariantId,
                x.ProductName,
                x.VariantLabel,
                x.Sku,
                x.QuantityOnHand,
                x.QuantityReserved,
                x.AvailableQuantity))
            .ToListAsync(ct);

        var upcomingSessions = await _db.Sessions.AsNoTracking()
            .Where(s => s.IsActive && s.StartsAt >= now && s.StartsAt <= nextWeekEnd)
            .OrderBy(s => s.StartsAt)
            .Take(12)
            .Select(s => new UpcomingSessionSummaryDto(
                s.Id,
                s.Service.Translations
                    .Where(t => t.Locale == "tr")
                    .Select(t => t.Name)
                    .FirstOrDefault() ?? s.Service.Translations.Select(t => t.Name).FirstOrDefault() ?? "Atölye",
                s.Location != null ? s.Location.Name : null,
                s.StartsAt,
                s.EndsAt,
                s.Capacity,
                s.BookedCount))
            .ToListAsync(ct);

        return new AdminDashboardDto(
            todayOrderCount,
            todayRevenue,
            weekOrderCount,
            weekRevenue,
            pendingPaymentsCount,
            pendingReviewsCount,
            pendingCustomOrdersCount,
            pendingBookingsCount,
            LowStockThreshold,
            lowStockCount,
            lowStockItems,
            upcomingSessions);
    }
}
