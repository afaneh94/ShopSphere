using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ShopSphere.Services.Outbox;

/// <summary>Polls the outbox on a fixed interval and drains it batch by batch.</summary>
public sealed class OutboxProcessor(
    OutboxDispatcher dispatcher,
    IOptions<OutboxOptions> options,
    ILogger<OutboxProcessor> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var settings = options.Value;
        if (!settings.Enabled)
        {
            logger.LogInformation("Outbox processor is disabled");
            return;
        }

        using var timer = new PeriodicTimer(settings.PollingInterval);
        try
        {
            do
            {
                try
                {
                    // A full batch means there is probably more waiting: keep draining before sleeping.
                    while (await dispatcher.DispatchPendingAsync(stoppingToken) == settings.BatchSize) { }
                }
                catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
                {
                    // E.g. the database is briefly unreachable: log and try again on the next tick.
                    logger.LogError(ex, "Outbox dispatch cycle failed");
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
