using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using ShopSphere.Core.Entities;

namespace ShopSphere.IntegrationTests.Infrastructure;

/// <summary>
/// Test-only EF interceptor that makes a race deterministic: when armed for N participants, every
/// SaveChanges that inserts an Order waits until N of them have arrived. All racers have therefore read
/// the same product rowversion before any of them writes, so exactly one wins and the rest must hit the
/// optimistic concurrency check.
/// </summary>
public sealed class SaveChangesBarrier : SaveChangesInterceptor
{
    private readonly object _gate = new();
    private int _expected;
    private int _arrived;
    private TaskCompletionSource _release = NewSource();

    public void Arm(int participants)
    {
        lock (_gate)
        {
            _expected = participants;
            _arrived = 0;
            _release = NewSource();
        }
    }

    public void Disarm()
    {
        lock (_gate)
        {
            _expected = 0;
            _release.TrySetResult();
        }
    }

    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        var placesOrder = eventData.Context?.ChangeTracker.Entries<Order>().Any(e => e.State == EntityState.Added) == true;
        if (placesOrder)
        {
            Task wait;
            lock (_gate)
            {
                if (_expected == 0) return result;
                if (++_arrived >= _expected) _release.TrySetResult();
                wait = _release.Task;
            }
            await wait.WaitAsync(TimeSpan.FromSeconds(15), cancellationToken);
        }
        return result;
    }

    private static TaskCompletionSource NewSource() => new(TaskCreationOptions.RunContinuationsAsynchronously);
}
