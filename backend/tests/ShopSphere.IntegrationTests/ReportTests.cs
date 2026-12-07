using System.Globalization;
using ShopSphere.Core.DTOs;
using ShopSphere.Core.Entities;
using ShopSphere.Core.Enums;
using ShopSphere.IntegrationTests.Infrastructure;

namespace ShopSphere.IntegrationTests;

/// <summary>Exercises dbo.usp_GetDailySales, dbo.usp_GetTopProducts and dbo.vw_OrderSummary on real SQL Server.</summary>
public class ReportTests(ShopSphereApiFactory factory) : IntegrationTest(factory)
{
    private static readonly DateOnly Today = DateOnly.FromDateTime(DateTime.UtcNow);

    [Fact]
    public async Task SalesReport_CountsOnlyPaidOrdersInRange_FillsEmptyDays_AndRanksProducts()
    {
        var dayA = Today.AddDays(-3);
        var dayB = Today.AddDays(-1);
        await WithDbAsync(async db =>
        {
            db.Orders.AddRange(
                NewOrder(1, dayA, OrderStatus.Paid, (Data.LaptopId, "Laptop", 1000m, 1)),
                NewOrder(2, dayA, OrderStatus.Pending, (Data.MouseId, "Wireless Mouse", 25m, 2)),
                NewOrder(3, dayB, OrderStatus.Delivered, (Data.NovelId, "Mystery Novel", 15m, 3), (Data.MouseId, "Wireless Mouse", 25m, 1)),
                NewOrder(4, dayB, OrderStatus.Cancelled, (Data.LaptopId, "Laptop", 1000m, 5)),
                NewOrder(5, Today.AddDays(-30), OrderStatus.Shipped, (Data.LaptopId, "Laptop", 1000m, 1)));
            await db.SaveChangesAsync();
        });

        var admin = await ClientForAsync(TestData.AdminEmail);
        var from = Today.AddDays(-6).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var to = Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var report = await (await admin.GetAsync($"{V1}/admin/reports/sales?from={from}&to={to}&top=5")).ReadAsync<SalesReportDto>();

        Assert.Equal(1070m, report.TotalRevenue);
        Assert.Equal(2, report.TotalOrders);
        Assert.Equal(535m, report.AverageOrderValue);

        Assert.Equal(7, report.DailySales.Count); // one row per calendar day, including days without sales
        Assert.Equal(1000m, report.DailySales.Single(d => d.Date == dayA).Revenue);
        var b = report.DailySales.Single(d => d.Date == dayB);
        Assert.Equal((1, 4, 70m), (b.OrderCount, b.UnitsSold, b.Revenue));
        Assert.Equal(0m, report.DailySales.Single(d => d.Date == Today).Revenue);

        Assert.Equal(["Laptop", "Mystery Novel", "Wireless Mouse"], report.TopProducts.Select(p => p.ProductName));
        Assert.Equal(5, report.RecentOrders.Count); // the view lists all statuses
    }

    private Order NewOrder(int n, DateOnly day, OrderStatus status, params (int ProductId, string Name, decimal Price, int Qty)[] lines)
    {
        var order = new Order
        {
            OrderNumber = $"SS-TEST-{n}",
            UserId = Data.AliceId,
            Status = status,
            CreatedAt = day.ToDateTime(new TimeOnly(12, 0), DateTimeKind.Utc),
            ShippingFullName = "Alice", ShippingAddressLine = "1 St", ShippingCity = "C",
            ShippingPostalCode = "1", ShippingCountry = "X"
        };
        foreach (var (productId, name, price, qty) in lines)
            order.Items.Add(new OrderItem { ProductId = productId, ProductName = name, UnitPrice = price, Quantity = qty });
        order.TotalAmount = order.Items.Sum(i => i.UnitPrice * i.Quantity);
        return order;
    }
}
