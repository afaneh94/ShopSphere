using Microsoft.EntityFrameworkCore;
using ShopSphere.Core.Common;
using ShopSphere.Core.DTOs;
using ShopSphere.Core.Entities;
using ShopSphere.Core.Interfaces.Repositories;

namespace ShopSphere.Data.Repositories;

public class ProductRepository(ShopSphereDbContext context) : Repository<Product>(context), IProductRepository
{
    public Task<Product?> GetWithCategoryAsync(int id, CancellationToken ct = default) =>
        Set.Include(p => p.Category).FirstOrDefaultAsync(p => p.Id == id, ct);

    public async Task<PagedResult<Product>> SearchAsync(ProductQueryParameters q, CancellationToken ct = default)
    {
        var query = Set.AsNoTracking().Include(p => p.Category).AsQueryable();

        if (!q.IncludeInactive) query = query.Where(p => p.IsActive);
        if (q.CategoryId is { } categoryId) query = query.Where(p => p.CategoryId == categoryId);
        if (q.MinPrice is { } min) query = query.Where(p => p.Price >= min);
        if (q.MaxPrice is { } max) query = query.Where(p => p.Price <= max);

        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            var term = q.Search.Trim();
            query = query.Where(p => p.Name.Contains(term) || p.Description.Contains(term));
        }

        query = (q.SortBy, q.Descending) switch
        {
            (ProductSortBy.Name, false) => query.OrderBy(p => p.Name),
            (ProductSortBy.Name, true) => query.OrderByDescending(p => p.Name),
            (ProductSortBy.Price, false) => query.OrderBy(p => p.Price).ThenBy(p => p.Id),
            (ProductSortBy.Price, true) => query.OrderByDescending(p => p.Price).ThenBy(p => p.Id),
            // "Newest" defaults to newest-first; Descending=true flips it to oldest-first.
            (_, false) => query.OrderByDescending(p => p.CreatedAt).ThenByDescending(p => p.Id),
            (_, true) => query.OrderBy(p => p.CreatedAt).ThenBy(p => p.Id)
        };

        var total = await query.CountAsync(ct);
        var items = await query.Skip((q.Page - 1) * q.PageSize).Take(q.PageSize).ToListAsync(ct);
        return new PagedResult<Product>(items, total, q.Page, q.PageSize);
    }

    public async Task<IReadOnlyList<Product>> GetByIdsAsync(IEnumerable<int> ids, CancellationToken ct = default)
    {
        var idList = ids.Distinct().ToList();
        return await Set.Where(p => idList.Contains(p.Id)).ToListAsync(ct);
    }

    public void SetOriginalRowVersion(Product product, byte[] rowVersion) =>
        Context.Entry(product).Property(p => p.RowVersion).OriginalValue = rowVersion;
}
