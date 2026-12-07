using Microsoft.Extensions.Caching.Hybrid;
using ShopSphere.Core.DTOs;

namespace ShopSphere.Services.Catalog;

/// <summary>
/// Read-through cache for the hot, low-cardinality catalog reads: the category list (on every page) and
/// product details. Entries are invalidated explicitly on every write that changes them, and the TTLs
/// only bound staleness for the cases explicit invalidation cannot reach (other instances' in-memory L1).
///
/// Paged product search is deliberately NOT cached: its key space is the cross product of search text,
/// category, price range, sort and page, so the hit rate would be low, and any product write would have
/// to invalidate every page. SQL Server answers it from the (CategoryId, IsActive, Price) index.
/// </summary>
public sealed class CatalogCache(HybridCache cache)
{
    public const string CategoriesTag = "categories";
    public const string ProductsTag = "products";
    private const string CategoriesKey = "catalog:categories";

    private static readonly HybridCacheEntryOptions EntryOptions = new()
    {
        Expiration = TimeSpan.FromMinutes(5),          // L2 (Redis, when configured)
        LocalCacheExpiration = TimeSpan.FromSeconds(30) // L1 per instance: bounds cross-instance staleness
    };

    private static readonly string[] CategoryTags = [CategoriesTag];
    private static readonly string[] ProductTags = [ProductsTag];

    public ValueTask<IReadOnlyList<CategoryDto>> GetCategoriesAsync(
        Func<CancellationToken, ValueTask<IReadOnlyList<CategoryDto>>> factory, CancellationToken ct) =>
        cache.GetOrCreateAsync(CategoriesKey, factory, static (f, token) => f(token), EntryOptions, CategoryTags, ct);

    public ValueTask<ProductDto> GetProductAsync(
        int id, Func<CancellationToken, ValueTask<ProductDto>> factory, CancellationToken ct) =>
        cache.GetOrCreateAsync(ProductKey(id), factory, static (f, token) => f(token), EntryOptions, ProductTags, ct);

    public ValueTask InvalidateCategoriesAsync(CancellationToken ct) => cache.RemoveByTagAsync(CategoriesTag, ct);

    public async ValueTask InvalidateProductsAsync(IEnumerable<int> productIds, CancellationToken ct)
    {
        foreach (var id in productIds.Distinct())
            await cache.RemoveAsync(ProductKey(id), ct);
    }

    private static string ProductKey(int id) => $"catalog:product:{id}";
}
