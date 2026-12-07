using ShopSphere.Core.Domain;
using ShopSphere.Core.DTOs;
using ShopSphere.Core.Entities;

namespace ShopSphere.Services.Mapping;

/// <summary>Explicit, allocation-light mapping. Kept manual on purpose: easy to read, debug and refactor.</summary>
public static class MappingExtensions
{
    public static UserDto ToDto(this User user) =>
        new(user.Id, user.Email, user.FullName, user.Role.ToString());

    public static CategoryDto ToDto(this Category category, int productCount = 0) =>
        new(category.Id, category.Name, category.Slug, category.Description, productCount);

    public static ProductDto ToDto(this Product p) =>
        new(p.Id, p.Name, p.Slug, p.Description, p.Price, p.Stock, p.ImageUrl, p.IsActive,
            p.CategoryId, p.Category?.Name ?? string.Empty, p.CreatedAt,
            Convert.ToBase64String(p.RowVersion ?? []));

    public static CartDto ToDto(this Cart? cart)
    {
        if (cart is null) return new CartDto([], 0, 0m);

        var items = cart.Items
            .Where(i => i.Product is not null)
            .OrderBy(i => i.Product!.Name)
            .Select(i => new CartItemDto(
                i.ProductId, i.Product!.Name, i.Product.ImageUrl, i.Product.Price,
                i.Quantity, i.Product.Stock, i.Product.Price * i.Quantity))
            .ToList();

        return new CartDto(items, items.Sum(i => i.Quantity), items.Sum(i => i.LineTotal));
    }

    public static OrderDto ToDto(this Order o) =>
        new(o.Id, o.OrderNumber, o.Status.ToString(), o.TotalAmount, o.CreatedAt, o.UpdatedAt,
            o.User?.Email ?? string.Empty,
            new ShippingAddressDto(o.ShippingFullName, o.ShippingAddressLine, o.ShippingCity, o.ShippingPostalCode, o.ShippingCountry),
            o.Items.Select(i => new OrderItemDto(i.ProductId, i.ProductName, i.UnitPrice, i.Quantity, i.UnitPrice * i.Quantity)).ToList(),
            OrderStatusTransitions.NextStatuses(o.Status).Select(s => s.ToString()).ToList());
}
