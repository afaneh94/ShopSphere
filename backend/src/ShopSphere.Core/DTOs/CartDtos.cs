using System.ComponentModel.DataAnnotations;

namespace ShopSphere.Core.DTOs;

public sealed record CartItemDto(
    int ProductId,
    string ProductName,
    string ImageUrl,
    decimal UnitPrice,
    int Quantity,
    int AvailableStock,
    decimal LineTotal);

public sealed record CartDto(IReadOnlyList<CartItemDto> Items, int TotalQuantity, decimal Subtotal);

public sealed record AddCartItemRequest(
    [Range(1, int.MaxValue)] int ProductId,
    [Range(1, 100)] int Quantity);

public sealed record UpdateCartItemRequest([Range(1, 100)] int Quantity);
