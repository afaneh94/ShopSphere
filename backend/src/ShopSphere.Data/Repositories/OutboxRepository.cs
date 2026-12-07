using Microsoft.EntityFrameworkCore;
using ShopSphere.Core.Entities;
using ShopSphere.Core.Interfaces.Repositories;

namespace ShopSphere.Data.Repositories;

public class OutboxRepository(ShopSphereDbContext context) : IOutboxRepository
{
    public void Add(OutboxMessage message) => context.OutboxMessages.Add(message);

    public Task<OutboxMessage?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        context.OutboxMessages.FirstOrDefaultAsync(m => m.Id == id, ct);

    public async Task<IReadOnlyList<Guid>> ClaimBatchAsync(int batchSize, DateTime now, TimeSpan lease, int maxAttempts, CancellationToken ct = default)
    {
        var leaseUntil = now.Add(lease);

        // Classic SQL Server queue pattern, as one atomic statement:
        //   UPDLOCK  - rows we read are locked for update until the statement completes,
        //   READPAST - rows another dispatcher currently holds are skipped instead of waited on,
        //   ROWLOCK  - keep locks narrow so concurrent claimers do not escalate to page/table locks.
        // The lease (NextAttemptAt in the future) keeps the rows ours after the statement commits; if this
        // process dies, the lease simply expires and another instance picks the message up again.
        return await context.Database.SqlQuery<Guid>($"""
            WITH batch AS (
                SELECT TOP ({batchSize}) Id, NextAttemptAt, AttemptCount
                FROM dbo.OutboxMessages WITH (UPDLOCK, READPAST, ROWLOCK)
                WHERE ProcessedAt IS NULL
                  AND AttemptCount < {maxAttempts}
                  AND NextAttemptAt <= {now}
                ORDER BY NextAttemptAt, OccurredAt
            )
            UPDATE batch
            SET NextAttemptAt = {leaseUntil},
                AttemptCount  = AttemptCount + 1
            OUTPUT inserted.Id AS [Value];
            """).ToListAsync(ct);
    }
}

public class NotificationRepository(ShopSphereDbContext context) : INotificationRepository
{
    public void Add(Notification notification) => context.Notifications.Add(notification);

    public Task<bool> ExistsForMessageAsync(Guid sourceMessageId, int userId, CancellationToken ct = default) =>
        context.Notifications.AnyAsync(n => n.SourceMessageId == sourceMessageId && n.UserId == userId, ct);

    public async Task<IReadOnlyList<Notification>> GetLatestForUserAsync(int userId, int take, CancellationToken ct = default) =>
        await context.Notifications.AsNoTracking()
            .Where(n => n.UserId == userId)
            .OrderByDescending(n => n.CreatedAt).ThenByDescending(n => n.Id)
            .Take(take)
            .ToListAsync(ct);
}
