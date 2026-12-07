using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ShopSphere.Core.Interfaces.Services;
using ShopSphere.Services.Auth;
using ShopSphere.Services.Carts;
using ShopSphere.Services.Catalog;
using ShopSphere.Services.Diagnostics;
using ShopSphere.Services.Notifications;
using ShopSphere.Services.Orders;
using ShopSphere.Services.Outbox;
using ShopSphere.Services.Reports;

namespace ShopSphere.Services;

public static class DependencyInjection
{
    public static IServiceCollection AddServiceLayer(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<ShopSphereTelemetry>();
        services.AddSingleton<CatalogCache>();
        services.AddSingleton<IPasswordHasher, PasswordHasher>();
        services.AddSingleton<ITokenService, TokenService>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<ICategoryService, CategoryService>();
        services.AddScoped<IProductService, ProductService>();
        services.AddScoped<ICartService, CartService>();
        services.AddScoped<IOrderService, OrderService>();
        services.AddScoped<IReportService, ReportService>();
        services.AddScoped<INotificationService, NotificationService>();

        services.AddOutbox(configuration);
        services.AddOrderExpiry(configuration);
        return services;
    }

    private static void AddOrderExpiry(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<OrderExpiryOptions>()
            .Bind(configuration.GetSection(OrderExpiryOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        // Singleton + hosted service forwarding, so tests (and ops tooling) can trigger a sweep directly.
        services.AddSingleton<UnpaidOrderExpiryJob>();
        services.AddHostedService(sp => sp.GetRequiredService<UnpaidOrderExpiryJob>());
    }

    private static void AddOutbox(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<OutboxOptions>()
            .Bind(configuration.GetSection(OutboxOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddSingleton<OutboxDispatcher>();
        services.AddHostedService<OutboxProcessor>();

        services.AddSingleton<IEmailSender, LoggingEmailSender>();
        services.AddScoped<IOutboxMessageHandler, OrderPlacedEmailHandler>();
        services.AddScoped<IOutboxMessageHandler, OrderStatusChangedEmailHandler>();
        services.AddScoped<IOutboxMessageHandler, OrderPlacedInAppHandler>();
        services.AddScoped<IOutboxMessageHandler, OrderStatusChangedInAppHandler>();
    }
}
