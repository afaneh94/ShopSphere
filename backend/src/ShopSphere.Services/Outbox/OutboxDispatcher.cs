using System.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ShopSphere.Core.Interfaces;
using ShopSphere.Services.Diagnostics;

namespace ShopSphere.Services.Outbox;

/// <summary>
/// Claims due outbox messages and runs their handlers. Each message is processed in its own DI scope (own
/// DbContext): the handlers' database side effects and "mark as processed" are saved together, and a
/// failure in one message can never leave half-tracked entities behind for the next one.
/// </summary>
public sealed class OutboxDispatcher(
    IServiceScopeFactory scopeFactory,
    IOptions<OutboxOptions> options,
    TimeProvider clock,
    ShopSphereTelemetry telemetry,
    ILogger<OutboxDispatcher> logger)
{
    private const int MaxErrorLength = 2000;

    /// <summary>Processes one batch. Returns how many messages were claimed.</summary>
    public async Task<int> DispatchPendingAsync(CancellationToken ct)
    {
        var settings = options.Value;
        IReadOnlyList<Guid> claimed;
        await using (var scope = scopeFactory.CreateAsyncScope())
        {
            var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            claimed = await uow.Outbox.ClaimBatchAsync(
                settings.BatchSize, clock.GetUtcNow().UtcDateTime, settings.LeaseDuration, settings.MaxAttempts, ct);
        }

        foreach (var id in claimed)
        {
            ct.ThrowIfCancellationRequested();
            await ProcessAsync(id, ct);
        }
        return claimed.Count;
    }

    private async Task ProcessAsync(Guid messageId, CancellationToken ct)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var message = await uow.Outbox.GetByIdAsync(messageId, ct);
        if (message is null || message.ProcessedAt is not null) return;

        ActivityContext.TryParse(message.TraceParent, null, out var parent);
        using var activity = ShopSphereTelemetry.ActivitySource.StartActivity(
            $"outbox process {message.Type}", ActivityKind.Consumer, parent);
        activity?.SetTag("messaging.message.id", message.Id);
        using var logScope = logger.BeginScope(new Dictionary<string, object>
        {
            ["OutboxMessageId"] = message.Id,
            ["EventType"] = message.Type
        });

        try
        {
            var handlers = scope.ServiceProvider.GetServices<IOutboxMessageHandler>()
                .Where(h => h.EventType == message.Type)
                .ToList();
            if (handlers.Count == 0)
                logger.LogWarning("No handler registered for outbox event {EventType}; marking it processed", message.Type);

            foreach (var handler in handlers)
                await handler.HandleAsync(message, ct);

            message.ProcessedAt = clock.GetUtcNow().UtcDateTime;
            message.LastError = null;
            await uow.SaveChangesAsync(ct);
            telemetry.OutboxMessageDispatched(message.Type, "processed");
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            activity?.SetStatus(ActivityStatusCode.Error, ex.Message);
            await RecordFailureAsync(messageId, ex, ct);
        }
    }

    /// <summary>Uses a fresh scope so that nothing a failed handler added to its DbContext gets saved.</summary>
    private async Task RecordFailureAsync(Guid messageId, Exception exception, CancellationToken ct)
    {
        var settings = options.Value;
        await using var scope = scopeFactory.CreateAsyncScope();
        var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var message = await uow.Outbox.GetByIdAsync(messageId, ct);
        if (message is null) return;

        var error = $"{exception.GetType().Name}: {exception.Message}";
        message.LastError = error.Length > MaxErrorLength ? error[..MaxErrorLength] : error;
        message.NextAttemptAt = clock.GetUtcNow().UtcDateTime.Add(Backoff(message.AttemptCount));
        await uow.SaveChangesAsync(ct);

        var deadLettered = message.AttemptCount >= settings.MaxAttempts;
        telemetry.OutboxMessageDispatched(message.Type, deadLettered ? "dead-lettered" : "failed");
        if (deadLettered)
            logger.LogError(exception, "Outbox message {OutboxMessageId} ({EventType}) failed {Attempts} times and was parked",
                message.Id, message.Type, message.AttemptCount);
        else
            logger.LogWarning(exception, "Outbox message {OutboxMessageId} ({EventType}) failed on attempt {Attempt}; will retry",
                message.Id, message.Type, message.AttemptCount);
    }

    /// <summary>Exponential backoff: 2s, 4s, 8s ... capped at 5 minutes.</summary>
    internal static TimeSpan Backoff(int attempt) =>
        TimeSpan.FromSeconds(Math.Min(Math.Pow(2, Math.Max(1, attempt)), 300));
}
