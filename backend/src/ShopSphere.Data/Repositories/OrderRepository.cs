using Microsoft.EntityFrameworkCore;
using ShopSphere.Core.Common;
using ShopSphere.Core.DTOs;
using ShopSphere.Core.Entities;
using ShopSphere.Core.Enums;
using ShopSphere.Core.Interfaces.Repositories;

namespace ShopSphere.Data.Repositories;

public class OrderRepository(ShopSphereDbContext context) : Repository<Order>(context), IOrderRepository
{
    public Task<Order?> GetWithDetailsAsync(int id, CancellationToken ct = default) =>
        Set.Include(o => o.Items).Include(o => o.User)
           .FirstOrDefaultAsync(o => o.Id == id, ct);

    public async Task<PagedResult<Order>> GetPagedAsync(OrderQueryParameters query, int? userId, CancellationToken ct = default)
    {
        var source = Set.AsNoTracking().AsQueryable();

        if (userId is { } uid) source = source.Where(o => o.UserId == uid);
        if (query.Status is { } status) source = source.Where(o => o.Status == status);
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            source = source.Where(o => o.OrderNumber.Contains(term) || o.User!.Email.Contains(term));
        }

        var total = await source.CountAsync(ct);
        var items = await source
            .OrderByDescending(o => o.CreatedAt).ThenByDescending(o => o.Id)
            .Skip((query.Page - 1) * query.PageSize).Take(query.PageSize)
            .Include(o => o.Items).Include(o => o.User)
            .AsSplitQuery()
            .ToListAsync(ct);

        return new PagedResult<Order>(items, total, query.Page, query.PageSize);
    }

    public async Task<IReadOnlyList<int>> GetPendingOrderIdsCreatedBeforeAsync(DateTime cutoff, int take, CancellationToken ct = default) =>
        await Set.AsNoTracking()
            .Where(o => o.Status == OrderStatus.Pending && o.CreatedAt < cutoff)
            .OrderBy(o => o.CreatedAt)
            .Select(o => o.Id)
            .Take(take)
            .ToListAsync(ct);
}
