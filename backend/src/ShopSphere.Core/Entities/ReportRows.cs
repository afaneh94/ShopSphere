namespace ShopSphere.Core.Entities;

/// <summary>Row returned by dbo.usp_GetDailySales.</summary>
public class DailySalesRow
{
    public DateTime SalesDate { get; set; }
    public int OrderCount { get; set; }
    public int UnitsSold { get; set; }
    public decimal Revenue { get; set; }
}

/// <summary>Row returned by dbo.usp_GetTopProducts (keyless entity).</summary>
public class TopProductRow
{
    public int ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public int UnitsSold { get; set; }
    public decimal Revenue { get; set; }
}

/// <summary>Row of the dbo.vw_OrderSummary view (keyless entity).</summary>
public class OrderSummaryView
{
    public int OrderId { get; set; }
    public string OrderNumber { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public string CustomerEmail { get; set; } = string.Empty;
    public string CustomerName { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public int ItemCount { get; set; }
    public decimal TotalAmount { get; set; }
}
