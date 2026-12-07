using System.ComponentModel.DataAnnotations;
using ShopSphere.Core.Enums;

namespace ShopSphere.Core.DTOs;

public sealed record CheckoutRequest(
    [Required, MaxLength(100)] string FullName,
    [Required, MaxLength(200)] string AddressLine,
    [Required, MaxLength(100)] string City,
    [Required, MaxLength(20)] string PostalCode,
    [Required, MaxLength(100)] string Country);

public sealed record OrderItemDto(int ProductId, string ProductName, decimal UnitPrice, int Quantity, decimal LineTotal);

public sealed record ShippingAddressDto(string FullName, string AddressLine, string City, string PostalCode, string Country);

public sealed record OrderDto(
    int Id,
    string OrderNumber,
    string Status,
    decimal TotalAmount,
    DateTime CreatedAt,
    DateTime? UpdatedAt,
    string CustomerEmail,
    ShippingAddressDto ShippingAddress,
    IReadOnlyList<OrderItemDto> Items,
    IReadOnlyList<string> AllowedNextStatuses);

public sealed record UpdateOrderStatusRequest([Required] OrderStatus Status);

public sealed class OrderQueryParameters
{
    private int _pageSize = 10;
    private int _page = 1;

    public OrderStatus? Status { get; set; }
    public string? Search { get; set; }
    public int Page { get => _page; set => _page = value < 1 ? 1 : value; }
    public int PageSize { get => _pageSize; set => _pageSize = Math.Clamp(value, 1, 100); }
}

public sealed record NotificationDto(int Id, string Title, string Message, DateTime CreatedAt);

/// <param name="Replayed">True when the order was created by an earlier request with the same Idempotency-Key.</param>
public sealed record CheckoutResult(OrderDto Order, bool Replayed);
