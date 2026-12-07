using Microsoft.Extensions.DependencyInjection;
using ShopSphere.Core.Interfaces.Services;
using ShopSphere.Services.Auth;
using ShopSphere.Services.Carts;
using ShopSphere.Services.Catalog;
using ShopSphere.Services.Diagnostics;
using ShopSphere.Services.Orders;
using ShopSphere.Services.Reports;

namespace ShopSphere.Services;

public static class DependencyInjection
{
    public static IServiceCollection AddServiceLayer(this IServiceCollection services)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<ShopSphereTelemetry>();
        services.AddSingleton<IPasswordHasher, PasswordHasher>();
        services.AddSingleton<ITokenService, TokenService>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<ICategoryService, CategoryService>();
        services.AddScoped<IProductService, ProductService>();
        services.AddScoped<ICartService, CartService>();
        services.AddScoped<IOrderService, OrderService>();
        services.AddScoped<IReportService, ReportService>();
        return services;
    }
}
