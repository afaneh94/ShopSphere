using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ShopSphere.Data.Migrations
{
    /// <summary>
    /// Creates the reporting view and stored procedures used by the admin sales dashboard.
    /// A readable, standalone copy lives in database/reports.sql.
    /// Revenue only counts orders that were actually paid (Paid, Shipped, Delivered).
    /// </summary>
    public partial class AddReportingObjects : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(Exec("""
                CREATE OR ALTER VIEW dbo.vw_OrderSummary
                AS
                SELECT  o.Id            AS OrderId,
                        o.OrderNumber,
                        o.CreatedAt,
                        u.Email         AS CustomerEmail,
                        u.FullName      AS CustomerName,
                        o.[Status],
                        ISNULL(items.ItemCount, 0) AS ItemCount,
                        o.TotalAmount
                FROM    dbo.Orders AS o
                        INNER JOIN dbo.Users AS u ON u.Id = o.UserId
                        OUTER APPLY (SELECT SUM(oi.Quantity) AS ItemCount
                                     FROM   dbo.OrderItems AS oi
                                     WHERE  oi.OrderId = o.Id) AS items;
                """));

            migrationBuilder.Sql(Exec("""
                CREATE OR ALTER PROCEDURE dbo.usp_GetDailySales
                    @FromDate DATE,
                    @ToDate   DATE
                AS
                BEGIN
                    SET NOCOUNT ON;

                    IF @FromDate IS NULL OR @ToDate IS NULL OR @FromDate > @ToDate
                        THROW 50001, N'Invalid date range: @FromDate must be on or before @ToDate.', 1;

                    -- Calendar CTE produces one row per day so days without sales still appear (revenue 0).
                    WITH Calendar AS (
                        SELECT @FromDate AS SalesDate
                        UNION ALL
                        SELECT DATEADD(DAY, 1, SalesDate) FROM Calendar WHERE SalesDate < @ToDate
                    ),
                    PaidOrders AS (
                        SELECT  o.Id, CAST(o.CreatedAt AS DATE) AS SalesDate, o.TotalAmount
                        FROM    dbo.Orders AS o
                        WHERE   o.[Status] IN (N'Paid', N'Shipped', N'Delivered')
                          AND   o.CreatedAt >= @FromDate
                          AND   o.CreatedAt <  DATEADD(DAY, 1, @ToDate)
                    ),
                    DailyOrders AS (
                        SELECT SalesDate, COUNT(*) AS OrderCount, SUM(TotalAmount) AS Revenue
                        FROM   PaidOrders
                        GROUP BY SalesDate
                    ),
                    DailyUnits AS (
                        SELECT po.SalesDate, SUM(oi.Quantity) AS UnitsSold
                        FROM   PaidOrders AS po
                               INNER JOIN dbo.OrderItems AS oi ON oi.OrderId = po.Id
                        GROUP BY po.SalesDate
                    )
                    SELECT  CAST(c.SalesDate AS DATETIME2)                AS SalesDate,
                            ISNULL(d.OrderCount, 0)                       AS OrderCount,
                            ISNULL(u.UnitsSold, 0)                        AS UnitsSold,
                            CAST(ISNULL(d.Revenue, 0) AS DECIMAL(18, 2))  AS Revenue
                    FROM    Calendar AS c
                            LEFT JOIN DailyOrders AS d ON d.SalesDate = c.SalesDate
                            LEFT JOIN DailyUnits  AS u ON u.SalesDate = c.SalesDate
                    ORDER BY c.SalesDate
                    OPTION (MAXRECURSION 366);
                END
                """));

            migrationBuilder.Sql(Exec("""
                CREATE OR ALTER PROCEDURE dbo.usp_GetTopProducts
                    @FromDate DATE,
                    @ToDate   DATE,
                    @Top      INT = 5
                AS
                BEGIN
                    SET NOCOUNT ON;

                    SELECT TOP (@Top)
                            oi.ProductId,
                            p.[Name]                                  AS ProductName,
                            SUM(oi.Quantity)                          AS UnitsSold,
                            CAST(SUM(oi.Quantity * oi.UnitPrice) AS DECIMAL(18, 2)) AS Revenue
                    FROM    dbo.OrderItems AS oi
                            INNER JOIN dbo.Orders   AS o ON o.Id = oi.OrderId
                            INNER JOIN dbo.Products AS p ON p.Id = oi.ProductId
                    WHERE   o.[Status] IN (N'Paid', N'Shipped', N'Delivered')
                      AND   o.CreatedAt >= @FromDate
                      AND   o.CreatedAt <  DATEADD(DAY, 1, @ToDate)
                    GROUP BY oi.ProductId, p.[Name]
                    ORDER BY Revenue DESC, UnitsSold DESC;
                END
                """));
        }

        /// <summary>
        /// CREATE VIEW / CREATE PROCEDURE must be the first statement in a batch. Wrapping them in EXEC keeps
        /// the idempotent script (dotnet ef migrations script --idempotent) valid, where EF nests SQL in IF blocks.
        /// </summary>
        private static string Exec(string sql) => $"EXEC(N'{sql.Replace("'", "''")}');";

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP PROCEDURE IF EXISTS dbo.usp_GetTopProducts;");
            migrationBuilder.Sql("DROP PROCEDURE IF EXISTS dbo.usp_GetDailySales;");
            migrationBuilder.Sql("DROP VIEW IF EXISTS dbo.vw_OrderSummary;");
        }
    }
}
