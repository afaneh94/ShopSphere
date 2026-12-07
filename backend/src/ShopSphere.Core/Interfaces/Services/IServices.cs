using ShopSphere.Core.Common;
using ShopSphere.Core.DTOs;
using ShopSphere.Core.Entities;

namespace ShopSphere.Core.Interfaces.Services;

public interface IAuthService
{
    Task<AuthResponse> RegisterAsync(RegisterRequest request, CancellationToken ct = default);
    Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken ct = default);
    Task<UserDto> GetUserAsync(int userId, CancellationToken ct = default);

    /// <summary>Rotates a refresh token: the presented token is revoked and a new pair is issued.</summary>
    Task<AuthResponse> RefreshAsync(string refreshToken, CancellationToken ct = default);

    /// <summary>Revokes the session (token family) the refresh token belongs to. Unknown tokens are ignored.</summary>
    Task LogoutAsync(string refreshToken, CancellationToken ct = default);
}

public interface ITokenService
{
    (string Token, DateTime ExpiresAt) CreateToken(User user);
}

public interface IPasswordHasher
{
    string Hash(string password);
    bool Verify(string hash, string password);
}

public interface ICategoryService
{
    Task<IReadOnlyList<CategoryDto>> GetAllAsync(CancellationToken ct = default);
    Task<CategoryDto> GetByIdAsync(int id, CancellationToken ct = default);
    Task<CategoryDto> CreateAsync(CategoryUpsertRequest request, CancellationToken ct = default);
    Task<CategoryDto> UpdateAsync(int id, CategoryUpsertRequest request, CancellationToken ct = default);
    Task DeleteAsync(int id, CancellationToken ct = default);
}

public interface IProductService
{
    Task<PagedResult<ProductDto>> SearchAsync(ProductQueryParameters query, CancellationToken ct = default);
    Task<ProductDto> GetByIdAsync(int id, bool includeInactive, CancellationToken ct = default);
    Task<ProductDto> CreateAsync(ProductUpsertRequest request, CancellationToken ct = default);
    /// <summary>Updates a product if its current rowversion still equals <paramref name="expectedRowVersion"/> (If-Match).</summary>
    Task<ProductDto> UpdateAsync(int id, ProductUpsertRequest request, byte[] expectedRowVersion, CancellationToken ct = default);
    Task DeleteAsync(int id, CancellationToken ct = default);
}

public interface ICartService
{
    Task<CartDto> GetCartAsync(int userId, CancellationToken ct = default);
    Task<CartDto> AddItemAsync(int userId, AddCartItemRequest request, CancellationToken ct = default);
    Task<CartDto> UpdateItemAsync(int userId, int productId, int quantity, CancellationToken ct = default);
    Task<CartDto> RemoveItemAsync(int userId, int productId, CancellationToken ct = default);
    Task ClearAsync(int userId, CancellationToken ct = default);
}

public interface IOrderService
{
    /// <summary>Places an order from the cart. Repeating a call with the same key replays the first result.</summary>
    Task<CheckoutResult> CheckoutAsync(int userId, string idempotencyKey, CheckoutRequest request, CancellationToken ct = default);
    Task<PagedResult<OrderDto>> GetOrdersAsync(OrderQueryParameters query, int? userId, CancellationToken ct = default);
    Task<OrderDto> GetByIdAsync(int orderId, int requesterId, bool isAdmin, CancellationToken ct = default);
    Task<OrderDto> UpdateStatusAsync(int orderId, UpdateOrderStatusRequest request, CancellationToken ct = default);

    /// <summary>Ids of Pending orders older than <paramref name="cutoff"/> (candidates for automatic expiry).</summary>
    Task<IReadOnlyList<int>> GetExpiredUnpaidOrderIdsAsync(DateTime cutoff, int take, CancellationToken ct = default);

    /// <summary>Cancels the order through the normal status path (stock restored, event recorded) if it is still Pending and older than <paramref name="cutoff"/>.</summary>
    Task<bool> ExpireIfUnpaidAsync(int orderId, DateTime cutoff, CancellationToken ct = default);
}

public interface IReportService
{
    Task<SalesReportDto> GetSalesReportAsync(DateOnly? fromDate, DateOnly? toDate, int top, CancellationToken ct = default);
}

public interface INotificationService
{
    Task<IReadOnlyList<NotificationDto>> GetLatestAsync(int userId, CancellationToken ct = default);
}
