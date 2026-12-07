using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ShopSphere.Core.DTOs;
using ShopSphere.Core.Entities;
using ShopSphere.IntegrationTests.Infrastructure;
using ShopSphere.Services.Outbox;

namespace ShopSphere.IntegrationTests;

public class OutboxTests(ShopSphereApiFactory factory) : IntegrationTest(factory)
{
    private OutboxDispatcher Dispatcher => Factory.Services.GetRequiredService<OutboxDispatcher>();

    [Fact]
    public async Task Dispatch_ProcessesOrderPlaced_AndCreatesAnInAppNotification()
    {
        var alice = await ClientForAsync(TestData.AliceEmail);
        await AddToCartAsync(alice, Data.NovelId, 1);
        await CheckoutAsync(alice);

        var claimed = await Dispatcher.DispatchPendingAsync(CancellationToken.None);

        Assert.Equal(1, claimed);
        var message = await WithDbAsync(db => db.OutboxMessages.AsNoTracking().SingleAsync());
        Assert.NotNull(message.ProcessedAt);
        Assert.Equal(1, message.AttemptCount);
        Assert.Null(message.LastError);

        var notifications = await (await alice.GetAsync($"{V1}/notifications"))
            .ReadAsync<List<NotificationDto>>();
        Assert.Equal("Order placed", Assert.Single(notifications).Title);
    }

    [Fact]
    public async Task ProcessedMessages_AreNotDispatchedAgain()
    {
        var alice = await ClientForAsync(TestData.AliceEmail);
        await AddToCartAsync(alice, Data.NovelId, 1);
        await CheckoutAsync(alice);

        await Dispatcher.DispatchPendingAsync(CancellationToken.None);
        var second = await Dispatcher.DispatchPendingAsync(CancellationToken.None);

        Assert.Equal(0, second);
        Assert.Equal(1, await WithDbAsync(db => db.Notifications.CountAsync()));
    }

    [Fact]
    public async Task FailingHandler_RecordsError_SchedulesRetry_AndParksAfterMaxAttempts()
    {
        var id = await AddMessageAsync(FailingTestHandler.Type);

        await Dispatcher.DispatchPendingAsync(CancellationToken.None);

        var failed = await GetMessageAsync(id);
        Assert.Null(failed.ProcessedAt);
        Assert.Equal(1, failed.AttemptCount);
        Assert.Contains("SMTP server unavailable", failed.LastError, StringComparison.Ordinal);
        Assert.True(failed.NextAttemptAt > DateTime.UtcNow, "a failed message must back off before the next attempt");

        // Not due yet: the next poll leaves it alone.
        Assert.Equal(0, await Dispatcher.DispatchPendingAsync(CancellationToken.None));

        // Make it due on every poll; after MaxAttempts (5) it is parked and no longer claimed.
        for (var i = 0; i < 6; i++)
        {
            await MakeDueAsync(id);
            await Dispatcher.DispatchPendingAsync(CancellationToken.None);
        }

        var parked = await GetMessageAsync(id);
        Assert.Equal(5, parked.AttemptCount);
        Assert.Null(parked.ProcessedAt);
        Assert.Equal(5, Factory.HandlerLog.CallsFor(id));
    }

    [Fact]
    public async Task ConcurrentDispatchers_ProcessEveryMessageExactlyOnce()
    {
        var ids = new List<Guid>();
        for (var i = 0; i < 60; i++) ids.Add(await AddMessageAsync(CountingTestHandler.Type));

        // Four "instances" polling the same table at once: UPDLOCK + READPAST + lease must partition the work.
        await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Task.Run(async () =>
        {
            while (await Dispatcher.DispatchPendingAsync(CancellationToken.None) > 0) { }
        })));

        Assert.All(ids, id => Assert.Equal(1, Factory.HandlerLog.CallsFor(id)));
        Assert.Equal(60, await WithDbAsync(db => db.OutboxMessages.CountAsync(m => m.ProcessedAt != null && m.AttemptCount == 1)));
    }

    private async Task<Guid> AddMessageAsync(string type)
    {
        var message = OutboxMessage.Create(type, new { note = "test" }, DateTime.UtcNow.AddSeconds(-1), traceParent: null);
        await WithDbAsync(async db =>
        {
            db.OutboxMessages.Add(message);
            await db.SaveChangesAsync();
        });
        return message.Id;
    }

    private Task<OutboxMessage> GetMessageAsync(Guid id) =>
        WithDbAsync(db => db.OutboxMessages.AsNoTracking().SingleAsync(m => m.Id == id));

    private Task MakeDueAsync(Guid id) =>
        WithDbAsync(db => db.OutboxMessages.Where(m => m.Id == id)
            .ExecuteUpdateAsync(s => s.SetProperty(m => m.NextAttemptAt, DateTime.UtcNow.AddSeconds(-1))));
}
