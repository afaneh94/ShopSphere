using Microsoft.Extensions.Caching.Hybrid;

namespace ShopSphere.Api.Extensions;

public static class CachingExtensions
{
    /// <summary>
    /// HybridCache: in-process L1 plus an optional distributed L2. When <c>ConnectionStrings:Redis</c> is set
    /// (docker-compose does), Redis becomes the L2 automatically because HybridCache picks up the registered
    /// IDistributedCache. HybridCache also gives stampede protection: concurrent misses for one key run the
    /// factory once.
    /// </summary>
    public static IServiceCollection AddShopSphereCaching(this IServiceCollection services, IConfiguration configuration)
    {
        var redis = configuration.GetConnectionString("Redis");
        if (!string.IsNullOrWhiteSpace(redis))
        {
            services.AddStackExchangeRedisCache(options =>
            {
                options.Configuration = redis;
                options.InstanceName = "shopsphere:";
            });
        }

        services.AddHybridCache(options =>
        {
            options.MaximumPayloadBytes = 1024 * 1024;
            options.DefaultEntryOptions = new HybridCacheEntryOptions
            {
                Expiration = TimeSpan.FromMinutes(5),
                LocalCacheExpiration = TimeSpan.FromSeconds(30)
            };
        });
        return services;
    }
}
