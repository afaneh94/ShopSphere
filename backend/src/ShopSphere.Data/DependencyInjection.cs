using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ShopSphere.Core.Interfaces;
using ShopSphere.Data.Seed;

namespace ShopSphere.Data;

public static class DependencyInjection
{
    public static IServiceCollection AddDataLayer(this IServiceCollection services)
    {
        // The connection string is read when the first DbContext is built, not at registration time, so
        // configuration added later by the host (environment, test factories) is honoured.
        // No EnableRetryOnFailure: checkout and the outbox use explicit, user-initiated transactions.
        services.AddDbContext<ShopSphereDbContext>((sp, options) =>
        {
            var connectionString = sp.GetRequiredService<IConfiguration>().GetConnectionString("DefaultConnection")
                ?? throw new InvalidOperationException("Connection string 'DefaultConnection' is not configured.");

            options.UseSqlServer(connectionString, sql =>
                sql.MigrationsAssembly(typeof(ShopSphereDbContext).Assembly.FullName));

            // Lets the host (or a test) plug in EF interceptors without touching this layer.
            options.AddInterceptors(sp.GetServices<IInterceptor>());
        });

        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<DbSeeder>();
        return services;
    }
}
