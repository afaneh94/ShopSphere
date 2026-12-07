using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using ShopSphere.Core.Entities;
using ShopSphere.Core.Interfaces.Repositories;

namespace ShopSphere.Data.Repositories;

/// <summary>
/// Reporting queries backed by stored procedures and a view (see the AddReportingObjects migration
/// and database/reports.sql). Demonstrates both <c>SqlQuery&lt;T&gt;</c> for unmapped types and
/// <c>FromSqlRaw</c> on a keyless entity.
/// </summary>
public class ReportRepository(ShopSphereDbContext context) : IReportRepository
{
    public async Task<IReadOnlyList<DailySalesRow>> GetDailySalesAsync(DateTime fromDate, DateTime toDate, CancellationToken ct = default)
    {
        // Interpolated values become SqlParameters, so this is injection-safe.
        return await context.Database
            .SqlQuery<DailySalesRow>($"EXEC dbo.usp_GetDailySales @FromDate = {fromDate}, @ToDate = {toDate}")
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<TopProductRow>> GetTopProductsAsync(DateTime fromDate, DateTime toDate, int top, CancellationToken ct = default)
    {
        var parameters = new[]
        {
            new SqlParameter("@FromDate", System.Data.SqlDbType.DateTime2) { Value = fromDate },
            new SqlParameter("@ToDate", System.Data.SqlDbType.DateTime2) { Value = toDate },
            new SqlParameter("@Top", System.Data.SqlDbType.Int) { Value = top }
        };

        // EXEC is not composable, so materialize directly without additional LINQ operators.
        var rows = await context.TopProductRows
            .FromSqlRaw("EXEC dbo.usp_GetTopProducts @FromDate, @ToDate, @Top", parameters)
            .AsNoTracking()
            .ToListAsync(ct);

        return rows;
    }

    public async Task<IReadOnlyList<OrderSummaryView>> GetRecentOrdersAsync(int count, CancellationToken ct = default) =>
        await context.OrderSummaries.AsNoTracking()
            .OrderByDescending(o => o.CreatedAt)
            .Take(count)
            .ToListAsync(ct);
}
