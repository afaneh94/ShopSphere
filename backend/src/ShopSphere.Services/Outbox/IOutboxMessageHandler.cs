using ShopSphere.Core.Entities;

namespace ShopSphere.Services.Outbox;

/// <summary>
/// Reacts to one outbox event type. Delivery is at-least-once, so handlers must be idempotent (or, like
/// the simulated email sender, tolerate an occasional duplicate).
/// </summary>
public interface IOutboxMessageHandler
{
    string EventType { get; }
    Task HandleAsync(OutboxMessage message, CancellationToken ct);
}

/// <summary>Typed base class: deserializes the payload once and hands the event to the handler.</summary>
public abstract class OutboxMessageHandler<TEvent>(string eventType) : IOutboxMessageHandler
{
    public string EventType { get; } = eventType;

    public Task HandleAsync(OutboxMessage message, CancellationToken ct) =>
        HandleAsync(message.Deserialize<TEvent>(), message, ct);

    protected abstract Task HandleAsync(TEvent @event, OutboxMessage message, CancellationToken ct);
}
