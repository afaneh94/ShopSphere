using ShopSphere.Core.DTOs;
using ShopSphere.Core.Exceptions;
using ShopSphere.Core.Interfaces;
using ShopSphere.Core.Interfaces.Services;
using ShopSphere.Services.Mapping;
using CartEntity = ShopSphere.Core.Entities.Cart;
using CartItemEntity = ShopSphere.Core.Entities.CartItem;

namespace ShopSphere.Services.Carts;

/// <summary>Server-side cart, one per user. Quantities are validated against current stock.</summary>
public sealed class CartService(IUnitOfWork uow) : ICartService
{
    public async Task<CartDto> GetCartAsync(int userId, CancellationToken ct = default) =>
        (await uow.Carts.GetByUserIdAsync(userId, ct)).ToDto();

    public async Task<CartDto> AddItemAsync(int userId, AddCartItemRequest request, CancellationToken ct = default)
    {
        if (request.Quantity <= 0) throw new BusinessRuleException("Quantity must be at least 1.");

        var product = await uow.Products.GetByIdAsync(request.ProductId, ct);
        if (product is null || !product.IsActive) throw NotFoundException.For("Product", request.ProductId);

        var cart = await GetOrCreateCartAsync(userId, ct);
        var item = cart.Items.FirstOrDefault(i => i.ProductId == request.ProductId);
        var newQuantity = (item?.Quantity ?? 0) + request.Quantity;

        if (newQuantity > product.Stock)
            throw new BusinessRuleException($"Only {product.Stock} unit(s) of '{product.Name}' are in stock.");

        if (item is null)
            cart.Items.Add(new CartItemEntity { ProductId = product.Id, Product = product, Quantity = newQuantity });
        else
            item.Quantity = newQuantity;

        cart.UpdatedAt = DateTime.UtcNow;
        await uow.SaveChangesAsync(ct);
        return cart.ToDto();
    }

    public async Task<CartDto> UpdateItemAsync(int userId, int productId, int quantity, CancellationToken ct = default)
    {
        if (quantity <= 0) throw new BusinessRuleException("Quantity must be at least 1. Use remove to delete an item.");

        var cart = await uow.Carts.GetByUserIdAsync(userId, ct);
        var item = cart?.Items.FirstOrDefault(i => i.ProductId == productId)
                   ?? throw new NotFoundException($"Product '{productId}' is not in your cart.");

        if (quantity > item.Product!.Stock)
            throw new BusinessRuleException($"Only {item.Product.Stock} unit(s) of '{item.Product.Name}' are in stock.");

        item.Quantity = quantity;
        cart!.UpdatedAt = DateTime.UtcNow;
        await uow.SaveChangesAsync(ct);
        return cart.ToDto();
    }

    public async Task<CartDto> RemoveItemAsync(int userId, int productId, CancellationToken ct = default)
    {
        var cart = await uow.Carts.GetByUserIdAsync(userId, ct);
        var item = cart?.Items.FirstOrDefault(i => i.ProductId == productId)
                   ?? throw new NotFoundException($"Product '{productId}' is not in your cart.");

        cart!.Items.Remove(item);
        cart.UpdatedAt = DateTime.UtcNow;
        await uow.SaveChangesAsync(ct);
        return cart.ToDto();
    }

    public async Task ClearAsync(int userId, CancellationToken ct = default)
    {
        var cart = await uow.Carts.GetByUserIdAsync(userId, ct);
        if (cart is null || cart.Items.Count == 0) return;

        cart.Items.Clear();
        cart.UpdatedAt = DateTime.UtcNow;
        await uow.SaveChangesAsync(ct);
    }

    private async Task<CartEntity> GetOrCreateCartAsync(int userId, CancellationToken ct)
    {
        var cart = await uow.Carts.GetByUserIdAsync(userId, ct);
        if (cart is not null) return cart;

        cart = new CartEntity { UserId = userId };
        await uow.Carts.AddAsync(cart, ct);
        return cart;
    }
}
