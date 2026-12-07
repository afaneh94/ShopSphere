using Microsoft.EntityFrameworkCore;
using ShopSphere.Core.DTOs;
using ShopSphere.Core.Exceptions;
using ShopSphere.Data;
using ShopSphere.Services.Carts;
using ShopSphere.Tests.Infrastructure;

namespace ShopSphere.Tests.Services;

public class CartServiceTests
{
    private readonly TestDatabase _db = new();
    private readonly SeededData _seed;

    public CartServiceTests() => _seed = _db.Seed();

    private CartService CreateService(out ShopSphereDbContext context)
    {
        context = _db.CreateContext();
        return new CartService(new UnitOfWork(context));
    }

    [Fact]
    public async Task AddItem_CreatesCartOnFirstUse_AndCalculatesTotals()
    {
        var service = CreateService(out _);

        var cart = await service.AddItemAsync(_seed.CustomerId, new AddCartItemRequest(_seed.PhoneId, 2));

        var line = Assert.Single(cart.Items);
        Assert.Equal(2, line.Quantity);
        Assert.Equal(1000m, cart.Subtotal);
    }

    [Fact]
    public async Task AddItem_SameProductTwice_MergesQuantityIntoOneLine()
    {
        var service = CreateService(out _);
        await service.AddItemAsync(_seed.CustomerId, new AddCartItemRequest(_seed.CableId, 1));

        var cart = await service.AddItemAsync(_seed.CustomerId, new AddCartItemRequest(_seed.CableId, 3));

        Assert.Equal(4, Assert.Single(cart.Items).Quantity);
        await using var verify = _db.CreateContext();
        Assert.Equal(1, await verify.CartItems.CountAsync());
    }

    [Fact]
    public async Task AddItem_ExceedingStock_IsRejected()
    {
        var service = CreateService(out _);
        await service.AddItemAsync(_seed.CustomerId, new AddCartItemRequest(_seed.PhoneId, 4));

        // 4 already in cart + 2 more > 5 in stock
        await Assert.ThrowsAsync<BusinessRuleException>(() =>
            service.AddItemAsync(_seed.CustomerId, new AddCartItemRequest(_seed.PhoneId, 2)));
    }

    [Fact]
    public async Task AddItem_InactiveProduct_ReturnsNotFound()
    {
        var service = CreateService(out _);

        await Assert.ThrowsAsync<NotFoundException>(() =>
            service.AddItemAsync(_seed.CustomerId, new AddCartItemRequest(_seed.RetiredProductId, 1)));
    }

    [Fact]
    public async Task UpdateAndRemove_ModifyPersistedCart()
    {
        await CreateService(out _).AddItemAsync(_seed.CustomerId, new AddCartItemRequest(_seed.PhoneId, 1));
        await CreateService(out _).AddItemAsync(_seed.CustomerId, new AddCartItemRequest(_seed.CableId, 1));

        var updated = await CreateService(out _).UpdateItemAsync(_seed.CustomerId, _seed.CableId, 5);
        Assert.Equal(5, updated.Items.Single(i => i.ProductId == _seed.CableId).Quantity);

        var afterRemove = await CreateService(out _).RemoveItemAsync(_seed.CustomerId, _seed.PhoneId);
        Assert.DoesNotContain(afterRemove.Items, i => i.ProductId == _seed.PhoneId);

        await CreateService(out _).ClearAsync(_seed.CustomerId);
        var final = await CreateService(out _).GetCartAsync(_seed.CustomerId);
        Assert.Empty(final.Items);
    }

    [Fact]
    public async Task Carts_AreIsolatedPerUser()
    {
        await CreateService(out _).AddItemAsync(_seed.CustomerId, new AddCartItemRequest(_seed.PhoneId, 1));

        var otherCart = await CreateService(out _).GetCartAsync(_seed.OtherCustomerId);

        Assert.Empty(otherCart.Items);
    }
}
