using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using ShopSphere.Core.Interfaces.Repositories;

namespace ShopSphere.Data.Repositories;

public class Repository<T>(ShopSphereDbContext context) : IRepository<T> where T : class
{
    protected ShopSphereDbContext Context { get; } = context;
    protected DbSet<T> Set => Context.Set<T>();

    public virtual Task<T?> GetByIdAsync(int id, CancellationToken ct = default) =>
        Set.FindAsync([id], ct).AsTask();

    public async Task<IReadOnlyList<T>> ListAsync(Expression<Func<T, bool>>? predicate = null, CancellationToken ct = default)
    {
        IQueryable<T> query = Set;
        if (predicate is not null) query = query.Where(predicate);
        return await query.ToListAsync(ct);
    }

    public Task<bool> AnyAsync(Expression<Func<T, bool>> predicate, CancellationToken ct = default) =>
        Set.AnyAsync(predicate, ct);

    public async Task AddAsync(T entity, CancellationToken ct = default) => await Set.AddAsync(entity, ct);

    public void Update(T entity) => Set.Update(entity);

    public void Remove(T entity) => Set.Remove(entity);
}
