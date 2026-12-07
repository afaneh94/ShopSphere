using System.Text.Json;

namespace ShopSphere.Core.Entities;

/// <summary>
/// An integration event recorded in the same transaction as the business change that caused it
/// (transactional outbox). A background dispatcher delivers it afterwards, at least once.
/// </summary>
public class OutboxMessage
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);

    public Guid Id { get; set; }

    /// <summary>Stable, versioned event name (e.g. "order.placed.v1"), deliberately not a CLR type name.</summary>
    public string Type { get; set; } = string.Empty;

    public string Payload { get; set; } = string.Empty;
    public DateTime OccurredAt { get; set; }

    /// <summary>
    /// Earliest time the message may be (re)claimed. Claiming pushes it forward by the lease duration, a
    /// failure pushes it forward by the retry backoff.
    /// </summary>
    public DateTime NextAttemptAt { get; set; }

    /// <summary>Number of dispatch attempts so far (incremented when a dispatcher claims the message).</summary>
    public int AttemptCount { get; set; }

    public DateTime? ProcessedAt { get; set; }
    public string? LastError { get; set; }

    /// <summary>W3C traceparent of the request that produced the event, so dispatch spans join the same trace.</summary>
    public string? TraceParent { get; set; }

    public static OutboxMessage Create<TEvent>(string type, TEvent payload, DateTime occurredAt, string? traceParent) => new()
    {
        Id = Guid.NewGuid(),
        Type = type,
        Payload = JsonSerializer.Serialize(payload, SerializerOptions),
        OccurredAt = occurredAt,
        NextAttemptAt = occurredAt,
        TraceParent = traceParent
    };

    public TEvent Deserialize<TEvent>() =>
        JsonSerializer.Deserialize<TEvent>(Payload, SerializerOptions)
        ?? throw new InvalidOperationException($"Outbox message {Id} has an empty '{Type}' payload.");
}
