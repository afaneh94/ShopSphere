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

    public async Task<PagedResult<Product>> SearchAsync(ProductQueryParameters query, CancellationToken ct = default)
    {
        var source = Set.AsNoTracking().Include(p => p.Category).AsQueryable();

        if (!query.IncludeInactive) source = source.Where(p => p.IsActive);
        if (query.CategoryId is { } categoryId) source = source.Where(p => p.CategoryId == categoryId);
        if (query.MinPrice is { } min) source = source.Where(p => p.Price >= min);
        if (query.MaxPrice is { } max) source = source.Where(p => p.Price <= max);

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            source = source.Where(p => p.Name.Contains(term) || p.Description.Contains(term));
        }

        source = (query.SortBy, query.Descending) switch
        {
            (ProductSortBy.Name, false) => source.OrderBy(p => p.Name),
            (ProductSortBy.Name, true) => source.OrderByDescending(p => p.Name),
            (ProductSortBy.Price, false) => source.OrderBy(p => p.Price).ThenBy(p => p.Id),
            (ProductSortBy.Price, true) => source.OrderByDescending(p => p.Price).ThenBy(p => p.Id),
            // "Newest" defaults to newest-first; Descending=true flips it to oldest-first.
            (_, false) => source.OrderByDescending(p => p.CreatedAt).ThenByDescending(p => p.Id),
            (_, true) => source.OrderBy(p => p.CreatedAt).ThenBy(p => p.Id)
        };

        var total = await source.CountAsync(ct);
        var items = await source.Skip((query.Page - 1) * query.PageSize).Take(query.PageSize).ToListAsync(ct);
        return new PagedResult<Product>(items, total, query.Page, query.PageSize);
    }

    public async Task<IReadOnlyList<Product>> GetByIdsAsync(IEnumerable<int> ids, CancellationToken ct = default)
    {
        var idList = ids.Distinct().ToList();
        return await Set.Where(p => idList.Contains(p.Id)).ToListAsync(ct);
    }

    public void SetOriginalRowVersion(Product product, byte[] rowVersion) =>
        Context.Entry(product).Property(p => p.RowVersion).OriginalValue = rowVersion;
}
