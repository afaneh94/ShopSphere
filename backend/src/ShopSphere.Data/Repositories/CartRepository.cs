using Microsoft.EntityFrameworkCore;
using ShopSphere.Core.Entities;
using ShopSphere.Core.Interfaces.Repositories;

namespace ShopSphere.Data.Repositories;

public class CartRepository(ShopSphereDbContext context) : Repository<Cart>(context), ICartRepository
{
    public Task<Cart?> GetByUserIdAsync(int userId, CancellationToken ct = default) =>
        Set.Include(c => c.Items).ThenInclude(i => i.Product)
           .FirstOrDefaultAsync(c => c.UserId == userId, ct);
}
