using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShopSphere.Core.Common;
using ShopSphere.Core.DTOs;
using ShopSphere.Core.Interfaces.Services;

namespace ShopSphere.Api.Controllers;

[ApiController]
[Authorize(Roles = Roles.Admin)]
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/admin/reports")]
[Produces("application/json")]
public class AdminReportsController(IReportService reportService) : ControllerBase
{
    /// <summary>Sales dashboard data, computed by the dbo.usp_GetDailySales / dbo.usp_GetTopProducts stored procedures.</summary>
    /// <param name="from">Start date (inclusive), defaults to 29 days before <paramref name="to"/>.</param>
    /// <param name="to">End date (inclusive), defaults to today (UTC).</param>
    /// <param name="top">Number of top products to return (1-50).</param>
    [HttpGet("sales")]
    public async Task<ActionResult<SalesReportDto>> Sales([FromQuery] DateOnly? from, [FromQuery] DateOnly? to, [FromQuery] int top = 5, CancellationToken ct = default) =>
        Ok(await reportService.GetSalesReportAsync(from, to, top, ct));
}
