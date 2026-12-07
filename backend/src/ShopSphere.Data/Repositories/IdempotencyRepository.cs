using Microsoft.EntityFrameworkCore;
using ShopSphere.Core.Entities;
using ShopSphere.Core.Interfaces.Repositories;

namespace ShopSphere.Data.Repositories;

public class IdempotencyRepository(ShopSphereDbContext context) : IIdempotencyRepository
{
    public void Add(IdempotencyRecord record) => context.IdempotencyRecords.Add(record);

    public Task<IdempotencyRecord?> FindAsync(int userId, string key, CancellationToken ct = default) =>
        context.IdempotencyRecords.AsNoTracking().FirstOrDefaultAsync(r => r.UserId == userId && r.Key == key, ct);
}
