using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.DependencyInjection;
using ShopSphere.Services.Catalog;

namespace ShopSphere.Tests.Infrastructure;

/// <summary>A real in-memory HybridCache, fresh per call so tests never share cached entries.</summary>
public static class TestCache
{
    public static CatalogCache Create() =>
        new(new ServiceCollection().AddHybridCache().Services.BuildServiceProvider().GetRequiredService<HybridCache>());
}
