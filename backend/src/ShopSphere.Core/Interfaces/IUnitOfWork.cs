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

    /// <summary>Persists changes. Throws <see cref="Exceptions.ConcurrencyException"/> on rowversion conflicts.</summary>
    Task<int> SaveChangesAsync(CancellationToken ct = default);

    Task<IUnitOfWorkTransaction> BeginTransactionAsync(CancellationToken ct = default);
}

public interface IUnitOfWorkTransaction : IAsyncDisposable
{
    Task CommitAsync(CancellationToken ct = default);
    Task RollbackAsync(CancellationToken ct = default);
}
