namespace ShopSphere.Core.DTOs;

public sealed record DailySalesDto(DateOnly Date, int OrderCount, int UnitsSold, decimal Revenue);

public sealed record TopProductDto(int ProductId, string ProductName, int UnitsSold, decimal Revenue);

public sealed record RecentOrderDto(int OrderId, string OrderNumber, DateTime CreatedAt, string CustomerEmail, string Status, int ItemCount, decimal TotalAmount);

public sealed record SalesReportDto(
    DateOnly From,
    DateOnly To,
    decimal TotalRevenue,
    int TotalOrders,
    decimal AverageOrderValue,
    IReadOnlyList<DailySalesDto> DailySales,
    IReadOnlyList<TopProductDto> TopProducts,
    IReadOnlyList<RecentOrderDto> RecentOrders);
