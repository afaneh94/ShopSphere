using ShopSphere.Core.DTOs;
using ShopSphere.Data;
using ShopSphere.Services.Catalog;
using ShopSphere.Tests.Infrastructure;

namespace ShopSphere.Tests.Services;

public class CatalogCacheTests
{
    private readonly TestDatabase _db = new();
    private readonly CatalogCache _cache = TestCache.Create();

    private ProductService Products() => new(new UnitOfWork(_db.CreateContext()), _cache);
    private CategoryService Categories() => new(new UnitOfWork(_db.CreateContext()), _cache);

    [Fact]
    public async Task ProductDetails_AreServedFromCache_UntilTheProductIsUpdated()
    {
        var seed = _db.Seed();
        Assert.Equal(500m, (await Products().GetByIdAsync(seed.PhoneId, includeInactive: false)).Price);

        // A write that bypasses the service is invisible: proves the read came from the cache.
        await using (var db = _db.CreateContext())
        {
            (await db.Products.FindAsync(seed.PhoneId))!.Price = 1m;
            await db.SaveChangesAsync();
        }
        var cached = await Products().GetByIdAsync(seed.PhoneId, includeInactive: false);
        Assert.Equal(500m, cached.Price);

        // A write through the service invalidates the entry.
        var update = new ProductUpsertRequest
        {
            Name = cached.Name, Description = cached.Description, Price = 450m, Stock = cached.Stock,
            ImageUrl = cached.ImageUrl, CategoryId = cached.CategoryId, IsActive = true
        };
        await Products().UpdateAsync(seed.PhoneId, update, Convert.FromBase64String(cached.RowVersion));

        Assert.Equal(450m, (await Products().GetByIdAsync(seed.PhoneId, includeInactive: false)).Price);
    }

    [Fact]
    public async Task CategoryList_IsInvalidatedByTag_WhenACategoryIsCreated()
    {
        _db.Seed();
        Assert.Single(await Categories().GetAllAsync());

        await Categories().CreateAsync(new CategoryUpsertRequest("Garden", null));

        Assert.Equal(2, (await Categories().GetAllAsync()).Count);
    }

    [Fact]
    public async Task InactiveProduct_IsHiddenFromCustomers_EvenWhenCached()
    {
        var seed = _db.Seed();
        await Products().GetByIdAsync(seed.RetiredProductId, includeInactive: true); // admin warms the cache

        await Assert.ThrowsAsync<Core.Exceptions.NotFoundException>(() =>
            Products().GetByIdAsync(seed.RetiredProductId, includeInactive: false));
    }
}
