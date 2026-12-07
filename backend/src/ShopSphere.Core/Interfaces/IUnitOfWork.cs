using ShopSphere.Core.Interfaces.Repositories;

namespace ShopSphere.Core.Interfaces;

public interface IUnitOfWork
{
    IUserRepository Users { get; }
    IRefreshTokenRepository RefreshTokens { get; }
    ICategoryRepository Categories { get; }
    IProductRepository Products { get; }
    ICartRepository Carts { get; }
    IOrderRepository Orders { get; }
    IReportRepository Reports { get; }
    IOutboxRepository Outbox { get; }
    INotificationRepository Notifications { get; }
    IIdempotencyRepository IdempotencyRecords { get; }

    /// <summary>
    /// Persists changes. Throws <see cref="Exceptions.ConcurrencyException"/> on rowversion conflicts and
    /// <see cref="Exceptions.DuplicateKeyException"/> when a unique index rejects a row.
    /// </summary>
    Task<int> SaveChangesAsync(CancellationToken ct = default);

    Task<IUnitOfWorkTransaction> BeginTransactionAsync(CancellationToken ct = default);
}

public interface IUnitOfWorkTransaction : IAsyncDisposable
{
    Task CommitAsync(CancellationToken ct = default);
    Task RollbackAsync(CancellationToken ct = default);
}
