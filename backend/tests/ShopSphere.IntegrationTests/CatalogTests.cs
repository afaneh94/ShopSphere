using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using ShopSphere.Core.Common;
using ShopSphere.Core.DTOs;
using ShopSphere.IntegrationTests.Infrastructure;

namespace ShopSphere.IntegrationTests;

public class CatalogTests(ShopSphereApiFactory factory) : IntegrationTest(factory)
{
    [Fact]
    public async Task Search_FiltersByCategoryAndPrice_SortsAndPages()
    {
        var page1 = await (await Anonymous().GetAsync(
            $"{V1}/products?categoryId={Data.ElectronicsId}&minPrice=10&sortBy=Price&pageSize=1&page=1"))
            .ReadAsync<PagedResult<ProductDto>>();

        Assert.Equal(2, page1.TotalCount); // Laptop + Mouse; the inactive gadget is hidden, the 5.00 one too
        Assert.Equal(2, page1.TotalPages);
        Assert.Equal("Wireless Mouse", Assert.Single(page1.Items).Name);

        var page2 = await (await Anonymous().GetAsync(
            $"{V1}/products?categoryId={Data.ElectronicsId}&minPrice=10&sortBy=Price&pageSize=1&page=2"))
            .ReadAsync<PagedResult<ProductDto>>();
        Assert.Equal("Laptop", Assert.Single(page2.Items).Name);
    }

    [Fact]
    public async Task Search_ByText_MatchesNameAndDescription()
    {
        var result = await (await Anonymous().GetAsync($"{V1}/products?search=mystery"))
            .ReadAsync<PagedResult<ProductDto>>();
        Assert.Equal("Mystery Novel", Assert.Single(result.Items).Name);
    }

    [Fact]
    public async Task Search_WithInvertedPriceRange_IsABadRequest()
    {
        var response = await Anonymous().GetAsync($"{V1}/products?minPrice=100&maxPrice=10");
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task UnversionedAndUnknownVersionRoutes_AreNotServed()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await Anonymous().GetAsync("/api/products")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Anonymous().GetAsync("/api/v2/products")).StatusCode);

        var ok = await Anonymous().GetAsync($"{V1}/products");
        Assert.Equal("1.0", ok.Headers.GetValues("api-supported-versions").Single());
    }

    [Fact]
    public async Task ProductUpdate_UsesETagIfMatch_ForOptimisticConcurrency()
    {
        var admin = await ClientForAsync(TestData.AdminEmail);
        var get = await admin.GetAsync($"{V1}/products/{Data.MouseId}");
        var etag = get.Headers.ETag!;
        var product = await get.ReadAsync<ProductDto>();
        var body = new ProductUpsertRequest
        {
            Name = product.Name, Description = product.Description, Price = 30m, Stock = product.Stock,
            ImageUrl = product.ImageUrl, CategoryId = product.CategoryId, IsActive = true
        };

        // No If-Match: 428 Precondition Required.
        Assert.Equal((HttpStatusCode)428, (await admin.PutAsJsonAsync($"{V1}/products/{Data.MouseId}", body)).StatusCode);

        // Current ETag: 200 with a new ETag.
        var update = await PutWithIfMatchAsync(admin, Data.MouseId, body, etag);
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        Assert.NotEqual(etag, update.Headers.ETag);

        // The same (now stale) ETag again: 412 Precondition Failed, nothing written.
        var stale = await PutWithIfMatchAsync(admin, Data.MouseId, body with { Price = 99m }, etag);
        Assert.Equal(HttpStatusCode.PreconditionFailed, stale.StatusCode);
        Assert.Equal(30m, await WithDbAsync(db => db.Products.Where(p => p.Id == Data.MouseId).Select(p => p.Price).SingleAsync()));
    }

    [Fact]
    public async Task ProductDetails_AreCached_AndInvalidatedByAdminUpdate()
    {
        var first = await (await Anonymous().GetAsync($"{V1}/products/{Data.NovelId}")).ReadAsync<ProductDto>();

        // Changing the row behind the API's back is not visible: the response comes from the cache.
        await WithDbAsync(db => db.Products.Where(p => p.Id == Data.NovelId)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.Description, "changed directly in SQL")));
        var cached = await (await Anonymous().GetAsync($"{V1}/products/{Data.NovelId}")).ReadAsync<ProductDto>();
        Assert.Equal(first.Description, cached.Description);

        // An update through the API evicts the entry.
        var admin = await ClientForAsync(TestData.AdminEmail);
        // Admin reads bypass the cache, so this ETag is the authoritative rowversion.
        var etag = (await admin.GetAsync($"{V1}/products/{Data.NovelId}")).Headers.ETag!;
        var body = new ProductUpsertRequest
        {
            Name = "Mystery Novel (2nd ed.)", Description = first.Description, Price = first.Price, Stock = first.Stock,
            ImageUrl = first.ImageUrl, CategoryId = first.CategoryId, IsActive = true
        };
        Assert.Equal(HttpStatusCode.OK, (await PutWithIfMatchAsync(admin, Data.NovelId, body, etag)).StatusCode);

        var fresh = await (await Anonymous().GetAsync($"{V1}/products/{Data.NovelId}")).ReadAsync<ProductDto>();
        Assert.Equal("Mystery Novel (2nd ed.)", fresh.Name);
    }

    [Fact]
    public async Task InactiveProducts_AreHiddenFromCustomers_ButVisibleToAdmins()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await Anonymous().GetAsync($"{V1}/products/{Data.RetiredId}")).StatusCode);

        var admin = await ClientForAsync(TestData.AdminEmail);
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync($"{V1}/products/{Data.RetiredId}")).StatusCode);
    }

    private static Task<HttpResponseMessage> PutWithIfMatchAsync(HttpClient client, int productId, ProductUpsertRequest body, EntityTagHeaderValue etag)
    {
        var request = new HttpRequestMessage(HttpMethod.Put, $"{V1}/products/{productId}") { Content = JsonContent.Create(body) };
        request.Headers.IfMatch.Add(etag);
        return client.SendAsync(request);
    }
}
