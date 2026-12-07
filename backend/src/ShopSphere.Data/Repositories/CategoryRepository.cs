using Microsoft.EntityFrameworkCore;
using ShopSphere.Core.Entities;
using ShopSphere.Core.Interfaces.Repositories;

namespace ShopSphere.Data.Repositories;

public class CategoryRepository(ShopSphereDbContext context) : Repository<Category>(context), ICategoryRepository
{
    public async Task<IReadOnlyList<(Category Category, int ProductCount)>> ListWithProductCountsAsync(CancellationToken ct = default)
    {
        var rows = await Set.AsNoTracking()
            .OrderBy(c => c.Name)
            .Select(c => new { Category = c, Count = c.Products.Count(p => p.IsActive) })
            .ToListAsync(ct);

        return rows.Select(r => (r.Category, r.Count)).ToList();
    }

    public Task<bool> HasProductsAsync(int categoryId, CancellationToken ct = default) =>
        Context.Products.AnyAsync(p => p.CategoryId == categoryId, ct);
}
