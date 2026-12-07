using ShopSphere.Core.DTOs;
using ShopSphere.Core.Exceptions;
using ShopSphere.Core.Interfaces;
using ShopSphere.Core.Interfaces.Services;

namespace ShopSphere.Services.Reports;

public sealed class ReportService(IUnitOfWork uow, TimeProvider clock) : IReportService
{
    private const int MaxRangeDays = 366;

    public async Task<SalesReportDto> GetSalesReportAsync(DateOnly? fromDate, DateOnly? toDate, int top, CancellationToken ct = default)
    {
        var end = toDate ?? DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        var start = fromDate ?? end.AddDays(-29);

        if (start > end) throw new BusinessRuleException("'from' must be on or before 'to'.");
        if (end.DayNumber - start.DayNumber >= MaxRangeDays)
            throw new BusinessRuleException($"The date range cannot exceed {MaxRangeDays} days.");
        top = Math.Clamp(top, 1, 50);

        var rangeStart = start.ToDateTime(TimeOnly.MinValue);
        var rangeEnd = end.ToDateTime(TimeOnly.MinValue);

        // Sequential on purpose: a DbContext does not support concurrent operations.
        var daily = await uow.Reports.GetDailySalesAsync(rangeStart, rangeEnd, ct);
        var topProducts = await uow.Reports.GetTopProductsAsync(rangeStart, rangeEnd, top, ct);
        var recent = await uow.Reports.GetRecentOrdersAsync(5, ct);

        var totalRevenue = daily.Sum(d => d.Revenue);
        var totalOrders = daily.Sum(d => d.OrderCount);

        return new SalesReportDto(
            start, end, totalRevenue, totalOrders,
            totalOrders == 0 ? 0 : decimal.Round(totalRevenue / totalOrders, 2),
            daily.Select(d => new DailySalesDto(DateOnly.FromDateTime(d.SalesDate), d.OrderCount, d.UnitsSold, d.Revenue)).ToList(),
            topProducts.Select(p => new TopProductDto(p.ProductId, p.ProductName, p.UnitsSold, p.Revenue)).ToList(),
            recent.Select(r => new RecentOrderDto(r.OrderId, r.OrderNumber, r.CreatedAt, r.CustomerEmail, r.Status, r.ItemCount, r.TotalAmount)).ToList());
    }
}
