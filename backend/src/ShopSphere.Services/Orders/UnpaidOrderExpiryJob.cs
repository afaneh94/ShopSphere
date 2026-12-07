using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ShopSphere.Core.Exceptions;
using ShopSphere.Core.Interfaces.Services;

namespace ShopSphere.Services.Orders;

/// <summary>
/// Releases stock held by orders that were never paid. Every cancellation goes through the regular
/// status-change path, so stock restoration, the OrderStatusChanged event and cache invalidation behave
/// exactly as if an admin had cancelled the order. Safe to run on several instances: the per-order
/// re-check plus the rowversion on Products means a duplicate attempt fails or becomes a no-op.
/// </summary>
public sealed class UnpaidOrderExpiryJob(
    IServiceScopeFactory scopeFactory,
    IOptions<OrderExpiryOptions> options,
    TimeProvider clock,
    ILogger<UnpaidOrderExpiryJob> logger) : BackgroundService
{
    /// <summary>One sweep. Returns the number of orders cancelled.</summary>
    public async Task<int> RunOnceAsync(CancellationToken ct)
    {
        var settings = options.Value;
        var cutoff = clock.GetUtcNow().UtcDateTime - settings.PendingTimeout;

        IReadOnlyList<int> candidates;
        await using (var scope = scopeFactory.CreateAsyncScope())
        {
            candidates = await scope.ServiceProvider.GetRequiredService<IOrderService>()
                .GetExpiredUnpaidOrderIdsAsync(cutoff, settings.BatchSize, ct);
        }

        var expired = 0;
        foreach (var orderId in candidates)
        {
            // Own scope per order: a conflict on one order must not poison the DbContext used for the next.
            await using var scope = scopeFactory.CreateAsyncScope();
            try
            {
                if (await scope.ServiceProvider.GetRequiredService<IOrderService>().ExpireIfUnpaidAsync(orderId, cutoff, ct))
                    expired++;
            }
            catch (ConflictException ex)
            {
                logger.LogWarning(ex, "Could not expire order {OrderId}; it will be retried on the next sweep", orderId);
            }
        }

        if (expired > 0)
            logger.LogInformation("Cancelled {Count} unpaid order(s) older than {Cutoff:o}", expired, cutoff);
        return expired;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var settings = options.Value;
        if (!settings.Enabled)
        {
            logger.LogInformation("Unpaid order expiry is disabled");
            return;
        }

        using var timer = new PeriodicTimer(settings.SweepInterval);
        try
        {
            do
            {
                try
                {
                    await RunOnceAsync(stoppingToken);
                }
                catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
                {
                    logger.LogError(ex, "Unpaid order expiry sweep failed");
                }
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Normal shutdown.
        }
    }
}
