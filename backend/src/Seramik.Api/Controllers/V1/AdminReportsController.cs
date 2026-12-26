using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Seramik.Application.Common.Interfaces;
using Seramik.Application.Modules.Admin;
using Seramik.Domain.Modules.Orders;

namespace Seramik.Api.Controllers.V1;

[ApiController]
[Route("api/v1/admin/reports")]
[Authorize(Roles = "Admin,Staff")]
public sealed class AdminReportsController : ControllerBase
{
    private readonly IAppDbContext _db;

    public AdminReportsController(IAppDbContext db)
    {
        _db = db;
    }

    [HttpGet("sales")]
    public async Task<ActionResult<SalesReportDto>> GetSalesReport(
        [FromQuery] DateTimeOffset? from,
        [FromQuery] DateTimeOffset? to,
        CancellationToken ct = default)
    {
        var end = to ?? DateTimeOffset.UtcNow;
        var start = from ?? end.AddDays(-30);

        return Ok(await BuildReportAsync(start, end, ct));
    }

    [HttpGet("sales/csv")]
    public async Task<IActionResult> ExportSalesCsv(
        [FromQuery] DateTimeOffset? from,
        [FromQuery] DateTimeOffset? to,
        CancellationToken ct = default)
    {
        var end = to ?? DateTimeOffset.UtcNow;
        var start = from ?? end.AddDays(-30);

        var excluded = new[] { OrderStatus.PendingPayment, OrderStatus.PaymentFailed, OrderStatus.Cancelled };
        var orders = await _db.Orders.AsNoTracking()
            .Where(o => o.CreatedAt >= start && o.CreatedAt <= end && !excluded.Contains(o.Status))
            .OrderByDescending(o => o.CreatedAt)
            .Select(o => new
            {
                o.OrderNumber,
                Customer = o.ShippingFirstName + " " + o.ShippingLastName,
                o.Status,
                o.TotalAmount,
                o.Currency,
                o.CreatedAt
            })
            .ToListAsync(ct);

        var sb = new StringBuilder();
        sb.AppendLine("SiparisNo,Musteri,Durum,Tutar,ParaBirimi,Tarih");
        foreach (var o in orders)
        {
            sb.AppendLine(string.Join(",",
                EscapeCsvCell(o.OrderNumber),
                EscapeCsvCell(o.Customer),
                EscapeCsvCell(o.Status.ToString()),
                EscapeCsvCell(o.TotalAmount.ToString("F2")),
                EscapeCsvCell(o.Currency),
                EscapeCsvCell(o.CreatedAt.ToString("O"))));
        }

        var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray();
        return File(bytes, "text/csv; charset=utf-8", "satis-raporu.csv");
    }

    public static string EscapeCsvCell(string? value)
    {
        var v = value ?? string.Empty;
        if (v.Length > 0 && (v[0] == '=' || v[0] == '+' || v[0] == '-' || v[0] == '@' || v[0] == '\t' || v[0] == '\r'))
        {
            v = "'" + v;
        }
        if (v.Contains(',') || v.Contains('"') || v.Contains('\n') || v.Contains('\r'))
        {
            v = "\"" + v.Replace("\"", "\"\"") + "\"";
        }
        return v;
    }

    private async Task<SalesReportDto> BuildReportAsync(DateTimeOffset start, DateTimeOffset end, CancellationToken ct)
    {
        var excluded = new[] { OrderStatus.PendingPayment, OrderStatus.PaymentFailed, OrderStatus.Cancelled };

        var orders = await _db.Orders.AsNoTracking()
            .Where(o => o.CreatedAt >= start && o.CreatedAt <= end && !excluded.Contains(o.Status))
            .Select(o => new { o.Id, o.TotalAmount })
            .ToListAsync(ct);

        var orderIds = orders.Select(o => o.Id).ToList();

        var topProducts = orderIds.Count > 0
            ? await _db.OrderItems.AsNoTracking()
                .Where(i => orderIds.Contains(i.OrderId))
                .GroupBy(i => new { i.ProductId, i.ProductNameSnapshot })
                .OrderByDescending(g => g.Sum(x => x.Quantity))
                .Take(10)
                .Select(g => new TopProductReportDto(
                    g.Key.ProductId,
                    g.Key.ProductNameSnapshot,
                    g.Sum(x => x.Quantity),
                    g.Sum(x => x.TotalPrice)))
                .ToListAsync(ct)
            : [];

        var paymentBreakdown = await _db.Payments.AsNoTracking()
            .Where(p => p.CreatedAt >= start && p.CreatedAt <= end)
            .GroupBy(p => p.Status)
            .Select(g => new StatusBreakdownDto(g.Key.ToString(), g.Count(), g.Sum(x => x.Amount)))
            .ToListAsync(ct);

        var sessions = await _db.Sessions.AsNoTracking()
            .Where(s => s.IsActive && s.StartsAt >= start && s.StartsAt <= end)
            .Select(s => new { s.Capacity, s.BookedCount })
            .ToListAsync(ct);

        var totalCap = sessions.Sum(s => s.Capacity);
        var totalBooked = sessions.Sum(s => s.BookedCount);
        var occupancy = totalCap > 0 ? Math.Round((decimal)totalBooked * 100m / totalCap, 2) : 0m;

        return new SalesReportDto(
            start,
            end,
            orders.Count,
            orders.Sum(o => o.TotalAmount),
            topProducts,
            paymentBreakdown,
            totalCap,
            totalBooked,
            occupancy);
    }
}
