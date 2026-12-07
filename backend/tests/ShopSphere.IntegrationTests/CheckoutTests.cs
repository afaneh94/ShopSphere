using System.Net;
using Microsoft.EntityFrameworkCore;
using ShopSphere.Core.Common;
using ShopSphere.Core.DTOs;
using ShopSphere.Core.Events;
using ShopSphere.IntegrationTests.Infrastructure;

namespace ShopSphere.IntegrationTests;

public class CheckoutTests(ShopSphereApiFactory factory) : IntegrationTest(factory)
{
    [Fact]
    public async Task CartToCheckout_DecrementsStock_ClearsCart_AndOrderIsVisible()
    {
        var alice = await ClientForAsync(TestData.AliceEmail);
        await AddToCartAsync(alice, Data.LaptopId, 2);
        await AddToCartAsync(alice, Data.MouseId, 3);

        var response = await CheckoutAsync(alice);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var order = await response.ReadAsync<OrderDto>();
        Assert.Equal("Pending", order.Status);
        Assert.Equal(2 * 1000m + 3 * 25m, order.TotalAmount);
        Assert.Equal(new Uri($"http://localhost{V1}/orders/{order.Id}"), response.Headers.Location);

        Assert.Equal(8, await StockOfAsync(Data.LaptopId));
        Assert.Equal(97, await StockOfAsync(Data.MouseId));
        Assert.Empty((await (await alice.GetAsync($"{V1}/cart")).ReadAsync<CartDto>()).Items);

        var history = await (await alice.GetAsync($"{V1}/orders")).ReadAsync<PagedResult<OrderDto>>();
        Assert.Equal(order.Id, Assert.Single(history.Items).Id);
    }

    [Fact]
    public async Task Checkout_RecordsOrderPlacedInTheOutbox_InTheSameTransaction()
    {
        var alice = await ClientForAsync(TestData.AliceEmail);
        await AddToCartAsync(alice, Data.NovelId, 1);
        var order = await (await CheckoutAsync(alice)).ReadAsync<OrderDto>();

        var message = await WithDbAsync(db => db.OutboxMessages.AsNoTracking().SingleAsync());
        Assert.Equal(OrderEventTypes.OrderPlaced, message.Type);
        Assert.Equal(order.Id, message.Deserialize<OrderPlaced>().OrderId);
        Assert.Null(message.ProcessedAt);
    }

    [Fact]
    public async Task FailedCheckout_WritesNeitherOrderNorOutboxMessage()
    {
        var alice = await ClientForAsync(TestData.AliceEmail);
        await AddToCartAsync(alice, Data.LaptopId, 5);
        await WithDbAsync(db => db.Products.Where(p => p.Id == Data.LaptopId).ExecuteUpdateAsync(s => s.SetProperty(p => p.Stock, 3)));

        var response = await CheckoutAsync(alice);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, await WithDbAsync(db => db.Orders.CountAsync()));
        Assert.Equal(0, await WithDbAsync(db => db.OutboxMessages.CountAsync()));
        Assert.Equal(3, await StockOfAsync(Data.LaptopId));
    }

    [Fact]
    public async Task Checkout_WithoutIdempotencyKey_IsRejected()
    {
        var alice = await ClientForAsync(TestData.AliceEmail);
        await AddToCartAsync(alice, Data.MouseId, 1);

        var response = await alice.PostAsync($"{V1}/orders/checkout", System.Net.Http.Json.JsonContent.Create(Address));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, await WithDbAsync(db => db.Orders.CountAsync()));
    }

    [Fact]
    public async Task Checkout_RetriedWithSameKey_ReplaysTheOriginalOrder()
    {
        var alice = await ClientForAsync(TestData.AliceEmail);
        await AddToCartAsync(alice, Data.MouseId, 2);
        var key = Guid.NewGuid().ToString();

        var first = await CheckoutAsync(alice, key);
        var retry = await CheckoutAsync(alice, key);

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.Created, retry.StatusCode);
        Assert.False(first.Headers.Contains("Idempotent-Replayed"));
        Assert.Equal("true", retry.Headers.GetValues("Idempotent-Replayed").Single());
        Assert.Equal((await first.ReadAsync<OrderDto>()).Id, (await retry.ReadAsync<OrderDto>()).Id);

        Assert.Equal(1, await WithDbAsync(db => db.Orders.CountAsync()));
        Assert.Equal(98, await StockOfAsync(Data.MouseId));
    }

    [Fact]
    public async Task Checkout_ConcurrentDuplicatesWithSameKey_CreateExactlyOneOrder()
    {
        var alice = await ClientForAsync(TestData.AliceEmail);
        await AddToCartAsync(alice, Data.MouseId, 1);
        var key = Guid.NewGuid().ToString();

        var responses = await Task.WhenAll(Enumerable.Range(0, 3).Select(_ => CheckoutAsync(alice, key)));

        Assert.All(responses, r => Assert.Equal(HttpStatusCode.Created, r.StatusCode));
        var ids = await Task.WhenAll(responses.Select(async r => (await r.ReadAsync<OrderDto>()).Id));
        Assert.Single(ids.Distinct());
        Assert.Equal(1, await WithDbAsync(db => db.Orders.CountAsync()));
    }

    [Fact]
    public async Task Checkout_SameKeyDifferentPayload_Returns422()
    {
        var alice = await ClientForAsync(TestData.AliceEmail);
        await AddToCartAsync(alice, Data.MouseId, 1);
        var key = Guid.NewGuid().ToString();
        await CheckoutAsync(alice, key);

        var response = await CheckoutAsync(alice, key, Address with { City = "Somewhere else" });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
    }

    [Fact]
    public async Task IdempotencyKeys_AreScopedPerUser()
    {
        var key = Guid.NewGuid().ToString();
        var alice = await ClientForAsync(TestData.AliceEmail);
        var bob = await ClientForAsync(TestData.BobEmail);
        await AddToCartAsync(alice, Data.MouseId, 1);
        await AddToCartAsync(bob, Data.MouseId, 1);

        var a = await (await CheckoutAsync(alice, key)).ReadAsync<OrderDto>();
        var b = await (await CheckoutAsync(bob, key)).ReadAsync<OrderDto>();

        Assert.NotEqual(a.Id, b.Id);
    }

    private Task<int> StockOfAsync(int productId) =>
        WithDbAsync(db => db.Products.Where(p => p.Id == productId).Select(p => p.Stock).SingleAsync());
}
