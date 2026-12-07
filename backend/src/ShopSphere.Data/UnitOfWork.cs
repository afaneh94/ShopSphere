using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using ShopSphere.Core.Exceptions;
using ShopSphere.Core.Interfaces;
using ShopSphere.Core.Interfaces.Repositories;
using ShopSphere.Data.Repositories;

namespace ShopSphere.Data;

public sealed class UnitOfWork(ShopSphereDbContext context) : IUnitOfWork
{
    private IUserRepository? _users;
    private IRefreshTokenRepository? _refreshTokens;
    private ICategoryRepository? _categories;
    private IProductRepository? _products;
    private ICartRepository? _carts;
    private IOrderRepository? _orders;
    private IReportRepository? _reports;
    private IOutboxRepository? _outbox;
    private INotificationRepository? _notifications;
    private IIdempotencyRepository? _idempotency;

    public IUserRepository Users => _users ??= new UserRepository(context);
    public IRefreshTokenRepository RefreshTokens => _refreshTokens ??= new RefreshTokenRepository(context);
    public ICategoryRepository Categories => _categories ??= new CategoryRepository(context);
    public IProductRepository Products => _products ??= new ProductRepository(context);
    public ICartRepository Carts => _carts ??= new CartRepository(context);
    public IOrderRepository Orders => _orders ??= new OrderRepository(context);
    public IReportRepository Reports => _reports ??= new ReportRepository(context);
    public IOutboxRepository Outbox => _outbox ??= new OutboxRepository(context);
    public INotificationRepository Notifications => _notifications ??= new NotificationRepository(context);
    public IIdempotencyRepository IdempotencyRecords => _idempotency ??= new IdempotencyRepository(context);

    public async Task<int> SaveChangesAsync(CancellationToken ct = default)
    {
        try
        {
            return await context.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            throw new ConcurrencyException("The data was modified by another request. Please reload and try again.", ex);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            // 2601 = duplicate key in unique index, 2627 = unique/primary key constraint violation.
            throw new DuplicateKeyException("A row with the same unique key already exists.", ex);
        }
    }

    public async Task<IUnitOfWorkTransaction> BeginTransactionAsync(CancellationToken ct = default)
    {
        var transaction = await context.Database.BeginTransactionAsync(ct);
        return new EfTransaction(transaction);
    }

    private sealed class EfTransaction(IDbContextTransaction transaction) : IUnitOfWorkTransaction
    {
        public Task CommitAsync(CancellationToken ct = default) => transaction.CommitAsync(ct);
        public Task RollbackAsync(CancellationToken ct = default) => transaction.RollbackAsync(ct);
        public ValueTask DisposeAsync() => transaction.DisposeAsync();
    }
}
