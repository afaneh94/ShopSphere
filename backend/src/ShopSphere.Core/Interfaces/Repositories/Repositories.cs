using ShopSphere.Core.Common;
using ShopSphere.Core.DTOs;
using ShopSphere.Core.Entities;

namespace ShopSphere.Core.Interfaces.Repositories;

public interface IUserRepository : IRepository<User>
{
    Task<User?> GetByEmailAsync(string email, CancellationToken ct = default);
}

public interface IRefreshTokenRepository : IRepository<RefreshToken>
{
    Task<RefreshToken?> GetByHashAsync(string tokenHash, CancellationToken ct = default);

    /// <summary>
    /// Atomically revokes a token only if it is still active (conditional UPDATE). Returns false when another
    /// request revoked it first, which is how two concurrent refreshes with the same token are told apart.
    /// </summary>
    Task<bool> TryRevokeAsync(int id, DateTime now, string reason, string? replacedByTokenHash, CancellationToken ct = default);

    /// <summary>Revokes every still-active token of a family. Returns the number of tokens revoked.</summary>
    Task<int> RevokeFamilyAsync(Guid familyId, DateTime now, string reason, CancellationToken ct = default);
}

public interface ICategoryRepository : IRepository<Category>
{
    Task<IReadOnlyList<(Category Category, int ProductCount)>> ListWithProductCountsAsync(CancellationToken ct = default);
    Task<bool> HasProductsAsync(int categoryId, CancellationToken ct = default);
}

public interface IProductRepository : IRepository<Product>
{
    Task<Product?> GetWithCategoryAsync(int id, CancellationToken ct = default);
    Task<PagedResult<Product>> SearchAsync(ProductQueryParameters query, CancellationToken ct = default);
    Task<IReadOnlyList<Product>> GetByIdsAsync(IEnumerable<int> ids, CancellationToken ct = default);

    /// <summary>Sets the original rowversion so EF Core checks it on SaveChanges.</summary>
    void SetOriginalRowVersion(Product product, byte[] rowVersion);
}

public interface ICartRepository : IRepository<Cart>
{
    /// <summary>Loads the user's cart including items and their products (tracked).</summary>
    Task<Cart?> GetByUserIdAsync(int userId, CancellationToken ct = default);
}

public interface IOrderRepository : IRepository<Order>
{
    Task<Order?> GetWithDetailsAsync(int id, CancellationToken ct = default);
    Task<PagedResult<Order>> GetPagedAsync(OrderQueryParameters query, int? userId, CancellationToken ct = default);
}

public interface IReportRepository
{
    Task<IReadOnlyList<DailySalesRow>> GetDailySalesAsync(DateTime fromDate, DateTime toDate, CancellationToken ct = default);
    Task<IReadOnlyList<TopProductRow>> GetTopProductsAsync(DateTime fromDate, DateTime toDate, int top, CancellationToken ct = default);
    Task<IReadOnlyList<OrderSummaryView>> GetRecentOrdersAsync(int count, CancellationToken ct = default);
}
