using Microsoft.EntityFrameworkCore;
using ShopSphere.Core.Common;
using ShopSphere.Core.DTOs;
using ShopSphere.Core.Entities;
using ShopSphere.Core.Interfaces.Repositories;

namespace ShopSphere.Data.Repositories;

public class OrderRepository(ShopSphereDbContext context) : Repository<Order>(context), IOrderRepository
{
    public Task<Order?> GetWithDetailsAsync(int id, CancellationToken ct = default) =>
        Set.Include(o => o.Items).Include(o => o.User)
           .FirstOrDefaultAsync(o => o.Id == id, ct);

    public async Task<PagedResult<Order>> GetPagedAsync(OrderQueryParameters q, int? userId, CancellationToken ct = default)
    {
        var query = Set.AsNoTracking().AsQueryable();

        if (userId is { } uid) query = query.Where(o => o.UserId == uid);
        if (q.Status is { } status) query = query.Where(o => o.Status == status);
        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            var term = q.Search.Trim();
            query = query.Where(o => o.OrderNumber.Contains(term) || o.User!.Email.Contains(term));
        }

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(o => o.CreatedAt).ThenByDescending(o => o.Id)
            .Skip((q.Page - 1) * q.PageSize).Take(q.PageSize)
            .Include(o => o.Items).Include(o => o.User)
            .AsSplitQuery()
            .ToListAsync(ct);

        return new PagedResult<Order>(items, total, q.Page, q.PageSize);
    }
}
