using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ShopSphere.Core.DTOs;
using ShopSphere.Core.Enums;
using ShopSphere.Core.Events;
using ShopSphere.IntegrationTests.Infrastructure;
using ShopSphere.Services.Orders;

namespace ShopSphere.IntegrationTests;

public class OrderLifecycleTests(ShopSphereApiFactory factory) : IntegrationTest(factory)
{
    [Fact]
    public async Task Admin_MovesOrderThroughTheHappyPath_AndEachChangeIsRecorded()
    {
        var order = await PlaceOrderAsync(Data.LaptopId, 1);
        var admin = await ClientForAsync(TestData.AdminEmail);

        foreach (var status in new[] { OrderStatus.Paid, OrderStatus.Shipped, OrderStatus.Delivered })
        {
            var response = await admin.PatchAsJsonAsync($"{V1}/admin/orders/{order.Id}/status", new UpdateOrderStatusRequest(status), Json.Options);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal(status.ToString(), (await response.ReadAsync<OrderDto>()).Status);
        }

        var events = await WithDbAsync(db => db.OutboxMessages.AsNoTracking()
            .Where(m => m.Type == OrderEventTypes.OrderStatusChanged).OrderBy(m => m.OccurredAt).ToListAsync());
        Assert.Equal(["Paid", "Shipped", "Delivered"], events.Select(e => e.Deserialize<OrderStatusChanged>().NewStatus));
    }

    [Theory]
    [InlineData(OrderStatus.Shipped)]   // must be paid first
    [InlineData(OrderStatus.Delivered)]
    public async Task InvalidTransitions_AreRejected(OrderStatus target)
    {
        var order = await PlaceOrderAsync(Data.MouseId, 1);
        var admin = await ClientForAsync(TestData.AdminEmail);

        var response = await admin.PatchAsJsonAsync($"{V1}/admin/orders/{order.Id}/status", new UpdateOrderStatusRequest(target), Json.Options);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Pending", await WithDbAsync(db => db.Orders.Where(o => o.Id == order.Id).Select(o => o.Status.ToString()).SingleAsync()));
    }

    [Fact]
    public async Task Cancelling_RestoresStock()
    {
        var order = await PlaceOrderAsync(Data.LaptopId, 4);
        Assert.Equal(6, await StockOfAsync(Data.LaptopId));
        var admin = await ClientForAsync(TestData.AdminEmail);

        var response = await admin.PatchAsJsonAsync($"{V1}/admin/orders/{order.Id}/status", new UpdateOrderStatusRequest(OrderStatus.Cancelled), Json.Options);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(10, await StockOfAsync(Data.LaptopId));
    }

    [Fact]
    public async Task ExpirySweep_CancelsOnlyStalePendingOrders_AndRestoresStock()
    {
        var stale = await PlaceOrderAsync(Data.LaptopId, 2);
        var fresh = await PlaceOrderAsync(Data.MouseId, 1, TestData.BobEmail);
        await WithDbAsync(db => db.Orders.Where(o => o.Id == stale.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(o => o.CreatedAt, DateTime.UtcNow.AddDays(-2))));

        var cancelled = await Factory.Services.GetRequiredService<UnpaidOrderExpiryJob>().RunOnceAsync(CancellationToken.None);

        Assert.Equal(1, cancelled);
        var statuses = await WithDbAsync(db => db.Orders.ToDictionaryAsync(o => o.Id, o => o.Status));
        Assert.Equal(OrderStatus.Cancelled, statuses[stale.Id]);
        Assert.Equal(OrderStatus.Pending, statuses[fresh.Id]);
        Assert.Equal(10, await StockOfAsync(Data.LaptopId));

        var reason = await WithDbAsync(async db => (await db.OutboxMessages.AsNoTracking()
            .SingleAsync(m => m.Type == OrderEventTypes.OrderStatusChanged)).Deserialize<OrderStatusChanged>().Reason);
        Assert.Contains("payment was not received", reason, StringComparison.Ordinal);
    }

    private async Task<OrderDto> PlaceOrderAsync(int productId, int quantity, string email = TestData.AliceEmail)
    {
        var client = await ClientForAsync(email);
        await AddToCartAsync(client, productId, quantity);
        var response = await CheckoutAsync(client);
        response.EnsureSuccessStatusCode();
        return await response.ReadAsync<OrderDto>();
    }

    private Task<int> StockOfAsync(int productId) =>
        WithDbAsync(db => db.Products.Where(p => p.Id == productId).Select(p => p.Stock).SingleAsync());
}
