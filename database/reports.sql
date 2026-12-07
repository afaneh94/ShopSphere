/* =====================================================================================
   ShopSphere - reporting objects and example analytical queries (SQL Server 2019+)

   The view and stored procedures below are also created by the EF Core migration
   "AddReportingObjects" (backend/src/ShopSphere.Data/Migrations). This file is the
   readable, standalone version: it is safe to re-run (CREATE OR ALTER) and can be
   executed with sqlcmd or SSMS against an existing ShopSphereDb:

     sqlcmd -S "(localdb)\MSSQLLocalDB" -d ShopSphereDb -I -i database/reports.sql

   Business rule used throughout: revenue only counts orders that were actually paid,
   i.e. Status IN ('Paid', 'Shipped', 'Delivered'). Pending and Cancelled are excluded.
   ===================================================================================== */

SET NOCOUNT ON;
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;  -- required by the persisted computed column OrderItems.LineTotal
GO

/* -------------------------------------------------------------------------------------
   1. View: one row per order with customer and item count.
      Used by the admin dashboard ("Recent orders") through a keyless EF Core entity.
   ------------------------------------------------------------------------------------- */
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
GO

/* -------------------------------------------------------------------------------------
   2. Daily sales for a date range (inclusive). A recursive calendar CTE guarantees one
      row per day, so charts get zero-revenue days instead of gaps.
      Called from EF Core with Database.SqlQuery<DailySalesRow>($"EXEC ...").
   ------------------------------------------------------------------------------------- */
CREATE OR ALTER PROCEDURE dbo.usp_GetDailySales
    @FromDate DATE,
    @ToDate   DATE
AS
BEGIN
    SET NOCOUNT ON;

    IF @FromDate IS NULL OR @ToDate IS NULL OR @FromDate > @ToDate
        THROW 50001, N'Invalid date range: @FromDate must be on or before @ToDate.', 1;

    WITH Calendar AS (
        SELECT @FromDate AS SalesDate
        UNION ALL
        SELECT DATEADD(DAY, 1, SalesDate) FROM Calendar WHERE SalesDate < @ToDate
    ),
    PaidOrders AS (
        -- Sargable range predicate (no function on CreatedAt) -> seeks on IX_Orders_Status_CreatedAt.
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
GO

/* -------------------------------------------------------------------------------------
   3. Top-N products by revenue for a date range.
      Called from EF Core with DbSet<TopProductRow>.FromSqlRaw("EXEC ...", params).
   ------------------------------------------------------------------------------------- */
CREATE OR ALTER PROCEDURE dbo.usp_GetTopProducts
    @FromDate DATE,
    @ToDate   DATE,
    @Top      INT = 5
AS
BEGIN
    SET NOCOUNT ON;

    SELECT TOP (@Top)
            oi.ProductId,
            p.[Name]                                            AS ProductName,
            SUM(oi.Quantity)                                    AS UnitsSold,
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
GO

/* -------------------------------------------------------------------------------------
   4. Example calls
   ------------------------------------------------------------------------------------- */
DECLARE @To   DATE = CAST(SYSUTCDATETIME() AS DATE);
DECLARE @From DATE = DATEADD(DAY, -29, @To);

EXEC dbo.usp_GetDailySales  @FromDate = @From, @ToDate = @To;
EXEC dbo.usp_GetTopProducts @FromDate = @From, @ToDate = @To, @Top = 5;

SELECT TOP (5) * FROM dbo.vw_OrderSummary ORDER BY CreatedAt DESC;
GO

/* -------------------------------------------------------------------------------------
   5. Example analytical queries
   ------------------------------------------------------------------------------------- */

-- 5a. Revenue by category with each category's share of total revenue (window function).
SELECT  c.[Name]                                          AS Category,
        SUM(oi.Quantity)                                  AS UnitsSold,
        SUM(oi.LineTotal)                                 AS Revenue,
        CAST(100.0 * SUM(oi.LineTotal)
             / NULLIF(SUM(SUM(oi.LineTotal)) OVER (), 0) AS DECIMAL(5, 2)) AS RevenueSharePct
FROM    dbo.OrderItems AS oi
        INNER JOIN dbo.Orders     AS o ON o.Id = oi.OrderId
        INNER JOIN dbo.Products   AS p ON p.Id = oi.ProductId
        INNER JOIN dbo.Categories AS c ON c.Id = p.CategoryId
WHERE   o.[Status] IN (N'Paid', N'Shipped', N'Delivered')
GROUP BY c.[Name]
ORDER BY Revenue DESC;

-- 5b. Customer value: order count, lifetime spend, rank and days since last order.
SELECT  u.Email,
        COUNT(o.Id)                                       AS PaidOrders,
        SUM(o.TotalAmount)                                AS LifetimeValue,
        DENSE_RANK() OVER (ORDER BY SUM(o.TotalAmount) DESC) AS ValueRank,
        DATEDIFF(DAY, MAX(o.CreatedAt), SYSUTCDATETIME()) AS DaysSinceLastOrder
FROM    dbo.Users AS u
        INNER JOIN dbo.Orders AS o ON o.UserId = u.Id
WHERE   o.[Status] IN (N'Paid', N'Shipped', N'Delivered')
GROUP BY u.Email
ORDER BY LifetimeValue DESC;

-- 5c. Restock candidates: active products whose stock covers less than ~2 weeks of recent demand.
WITH RecentDemand AS (
    SELECT  oi.ProductId, SUM(oi.Quantity) AS UnitsLast30Days
    FROM    dbo.OrderItems AS oi
            INNER JOIN dbo.Orders AS o ON o.Id = oi.OrderId
    WHERE   o.[Status] <> N'Cancelled'
      AND   o.CreatedAt >= DATEADD(DAY, -30, SYSUTCDATETIME())
    GROUP BY oi.ProductId
)
SELECT  p.Id, p.[Name], p.Stock, d.UnitsLast30Days,
        CAST(p.Stock / (d.UnitsLast30Days / 30.0) AS DECIMAL(10, 1)) AS DaysOfCover
FROM    dbo.Products AS p
        INNER JOIN RecentDemand AS d ON d.ProductId = p.Id
WHERE   p.IsActive = 1
  AND   p.Stock < (d.UnitsLast30Days / 30.0) * 14
ORDER BY DaysOfCover;
GO

/* -------------------------------------------------------------------------------------
   6. Index justification (all indexes are created by the EF Core migrations)

   IX_Orders_Status_CreatedAt (Status, CreatedAt) INCLUDE (TotalAmount)
     - Every revenue query filters on Status IN (...) AND a CreatedAt range. With Status as
       the leading key the optimizer does one range seek per status value, and including
       TotalAmount makes usp_GetDailySales' order aggregation fully covered (no key lookups).

   IX_Orders_UserId_CreatedAt (UserId, CreatedAt)
     - "My orders" page: WHERE UserId = @id ORDER BY CreatedAt DESC, paged. The index
       delivers rows already ordered, so no sort is needed. Also supports the FK.

   IX_OrderItems_ProductId (ProductId) INCLUDE (Quantity, UnitPrice)
     - usp_GetTopProducts groups order lines by product and sums Quantity * UnitPrice;
       the INCLUDE columns make that aggregation covered. Also supports the FK to Products.

   IX_OrderItems_OrderId (OrderId)
     - Joining order lines to orders (order details, daily units, the summary view).

   IX_Products_CategoryId_IsActive_Price (CategoryId, IsActive, Price)
     - The storefront's most common query: active products in a category within a price
       range. Equality columns first, range column (Price) last.

   Unique indexes (Users.Email, Products.Slug, Categories.Slug, Orders.OrderNumber,
   Carts.UserId, CartItems(CartId, ProductId)) enforce business invariants in the database,
   not just in application code - e.g. one cart per user and one line per product per cart.

   Trade-off: every index slows down writes. Orders/OrderItems are written once per checkout
   and read many times by reports, so read-optimised indexes are a good trade here.
   ------------------------------------------------------------------------------------- */
