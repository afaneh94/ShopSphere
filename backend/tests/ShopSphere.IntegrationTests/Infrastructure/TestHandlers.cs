using System.Collections.Concurrent;
using ShopSphere.Core.Entities;
using ShopSphere.Services.Outbox;

namespace ShopSphere.IntegrationTests.Infrastructure;

/// <summary>Records which outbox messages test handlers saw (shared across scopes).</summary>
public sealed class TestHandlerLog
{
    private readonly ConcurrentDictionary<Guid, int> _calls = new();

    public void Record(Guid messageId) => _calls.AddOrUpdate(messageId, 1, (_, n) => n + 1);
    public int CallsFor(Guid messageId) => _calls.GetValueOrDefault(messageId);
    public IReadOnlyDictionary<Guid, int> Calls => _calls;
    public void Clear() => _calls.Clear();
}

public sealed class CountingTestHandler(TestHandlerLog log) : IOutboxMessageHandler
{
    public const string Type = "test.counting.v1";
    public string EventType => Type;

    public async Task HandleAsync(OutboxMessage message, CancellationToken ct)
    {
        log.Record(message.Id);
        await Task.Delay(5, ct); // widen the window in which a second dispatcher could grab the same row
    }
}

public sealed class FailingTestHandler(TestHandlerLog log) : IOutboxMessageHandler
{
    public const string Type = "test.failing.v1";
    public string EventType => Type;

    public Task HandleAsync(OutboxMessage message, CancellationToken ct)
    {
        log.Record(message.Id);
        throw new InvalidOperationException("SMTP server unavailable (simulated)");
    }
}
