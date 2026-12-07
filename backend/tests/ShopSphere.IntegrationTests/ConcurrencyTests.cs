using System.Net;
using Microsoft.EntityFrameworkCore;
using ShopSphere.IntegrationTests.Infrastructure;

namespace ShopSphere.IntegrationTests;

public class ConcurrencyTests(ShopSphereApiFactory factory) : IntegrationTest(factory)
{
    [Fact]
    public async Task TwoShoppersBuyingTheLastUnit_OneWins_TheOtherGets409()
    {
        var alice = await ClientForAsync(TestData.AliceEmail);
        var bob = await ClientForAsync(TestData.BobEmail);
        await AddToCartAsync(alice, Data.LastUnitId, 1);
        await AddToCartAsync(bob, Data.LastUnitId, 1);

        // Both requests read Stock = 1 and the same rowversion, then write at the same moment.
        Factory.CheckoutBarrier.Arm(participants: 2);
        var responses = await Task.WhenAll(CheckoutAsync(alice), CheckoutAsync(bob));
        Factory.CheckoutBarrier.Disarm();

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
        var loser = Assert.Single(responses, r => r.StatusCode != HttpStatusCode.Created);
        Assert.Equal(HttpStatusCode.Conflict, loser.StatusCode);

        Assert.Equal(0, await WithDbAsync(db => db.Products.Where(p => p.Id == Data.LastUnitId).Select(p => p.Stock).SingleAsync()));
        Assert.Equal(1, await WithDbAsync(db => db.Orders.CountAsync()));
        Assert.Equal(1, await WithDbAsync(db => db.OutboxMessages.CountAsync())); // loser's event rolled back too

        // The loser's cart is untouched, so they can see what happened and adjust.
        Assert.Equal(1, await WithDbAsync(db => db.CartItems.CountAsync()));
    }
}
