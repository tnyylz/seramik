namespace Seramik.Application.Modules.Admin;

public sealed record LowStockAlertDto(
    Guid ProductId,
    Guid? ProductVariantId,
    string ProductName,
    string? VariantLabel,
    string? Sku,
    int QuantityOnHand,
    int QuantityReserved,
    int AvailableQuantity
);

public sealed record UpcomingSessionSummaryDto(
    Guid SessionId,
    string ServiceTitle,
    string? LocationName,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt,
    int Capacity,
    int BookedCount
);

public sealed record AdminDashboardDto(
    int TodayOrderCount,
    decimal TodayRevenue,
    int WeekOrderCount,
    decimal WeekRevenue,
    int PendingPaymentsCount,
    int PendingReviewsCount,
    int PendingCustomOrdersCount,
    int PendingBookingsCount,
    int LowStockThreshold,
    int LowStockCount,
    IReadOnlyList<LowStockAlertDto> LowStockItems,
    IReadOnlyList<UpcomingSessionSummaryDto> UpcomingSessions
);

public interface IAdminDashboardService
{
    Task<AdminDashboardDto> GetDashboardAsync(CancellationToken ct = default);
}
