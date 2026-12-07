using System.Diagnostics;
using Microsoft.Extensions.Logging;
using ShopSphere.Core.Common;
using ShopSphere.Core.Domain;
using ShopSphere.Core.DTOs;
using ShopSphere.Core.Entities;
using ShopSphere.Core.Enums;
using ShopSphere.Core.Exceptions;
using ShopSphere.Core.Interfaces;
using ShopSphere.Core.Interfaces.Services;
using ShopSphere.Services.Diagnostics;
using ShopSphere.Services.Mapping;

namespace ShopSphere.Services.Orders;

public sealed class OrderService(IUnitOfWork uow, ShopSphereTelemetry telemetry, ILogger<OrderService> logger) : IOrderService
{
    /// <summary>
    /// Converts the user's cart into an order atomically: validates stock, decrements it, snapshots prices
    /// and clears the cart in one transaction. Concurrent purchases of the same product are detected via the
    /// Product rowversion and surface as <see cref="ConflictException"/> (HTTP 409).
    /// Payment is simulated: orders start as Pending.
    /// </summary>
    public async Task<OrderDto> CheckoutAsync(int userId, CheckoutRequest request, CancellationToken ct = default)
    {
        var started = Stopwatch.GetTimestamp();
        var outcome = CheckoutOutcome.Rejected;
        try
        {
            var order = await PlaceOrderAsync(userId, request, ct);
            outcome = CheckoutOutcome.Placed;
            telemetry.OrderPlaced(order.TotalAmount);
            return order;
        }
        catch (ConflictException)
        {
            outcome = CheckoutOutcome.Conflict;
            throw;
        }
        finally
        {
            telemetry.CheckoutCompleted(outcome, Stopwatch.GetElapsedTime(started));
        }
    }

    private async Task<OrderDto> PlaceOrderAsync(int userId, CheckoutRequest request, CancellationToken ct)
    {
        var cart = await uow.Carts.GetByUserIdAsync(userId, ct);
        if (cart is null || cart.Items.Count == 0)
            throw new BusinessRuleException("Your cart is empty.");

        await using var transaction = await uow.BeginTransactionAsync(ct);

        var order = new Order
        {
            OrderNumber = GenerateOrderNumber(),
            UserId = userId,
            Status = OrderStatus.Pending,
            ShippingFullName = request.FullName.Trim(),
            ShippingAddressLine = request.AddressLine.Trim(),
            ShippingCity = request.City.Trim(),
            ShippingPostalCode = request.PostalCode.Trim(),
            ShippingCountry = request.Country.Trim()
        };

        // Validate every line first so a failure never leaves partially-decremented entities in the context.
        foreach (var item in cart.Items)
        {
            var product = item.Product ?? throw NotFoundException.For("Product", item.ProductId);
            if (!product.IsActive)
                throw new BusinessRuleException($"'{product.Name}' is no longer available.");
            if (item.Quantity > product.Stock)
                throw new BusinessRuleException($"Insufficient stock for '{product.Name}'. Available: {product.Stock}, requested: {item.Quantity}.");
        }

        foreach (var item in cart.Items)
        {
            var product = item.Product!;
            product.DecreaseStock(item.Quantity);
            order.Items.Add(new OrderItem
            {
                ProductId = product.Id,
                ProductName = product.Name,
                UnitPrice = product.Price,
                Quantity = item.Quantity
            });
        }

        order.TotalAmount = order.Items.Sum(i => i.UnitPrice * i.Quantity);
        await uow.Orders.AddAsync(order, ct);
        cart.Items.Clear();
        cart.UpdatedAt = DateTime.UtcNow;

        try
        {
            await uow.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch (ConcurrencyException ex)
        {
            await transaction.RollbackAsync(ct);
            logger.LogWarning(ex, "Checkout conflict for user {UserId}", userId);
            throw new ConflictException("Stock for one or more items changed while you were checking out. Please review your cart and try again.");
        }

        logger.LogInformation("Order {OrderNumber} created for user {UserId}, total {Total}", order.OrderNumber, userId, order.TotalAmount);
        var created = await uow.Orders.GetWithDetailsAsync(order.Id, ct);
        return (created ?? order).ToDto();
    }

    public async Task<PagedResult<OrderDto>> GetOrdersAsync(OrderQueryParameters query, int? userId, CancellationToken ct = default)
    {
        var page = await uow.Orders.GetPagedAsync(query, userId, ct);
        return new PagedResult<OrderDto>(page.Items.Select(o => o.ToDto()).ToList(), page.TotalCount, page.Page, page.PageSize);
    }

    public async Task<OrderDto> GetByIdAsync(int orderId, int requesterId, bool isAdmin, CancellationToken ct = default)
    {
        var order = await uow.Orders.GetWithDetailsAsync(orderId, ct);

        // Customers get 404 (not 403) for other users' orders so order ids cannot be probed.
        if (order is null || (!isAdmin && order.UserId != requesterId))
            throw NotFoundException.For("Order", orderId);

        return order.ToDto();
    }

    public async Task<OrderDto> UpdateStatusAsync(int orderId, UpdateOrderStatusRequest request, CancellationToken ct = default)
    {
        var order = await uow.Orders.GetWithDetailsAsync(orderId, ct) ?? throw NotFoundException.For("Order", orderId);
        var target = request.Status;

        if (!OrderStatusTransitions.CanTransition(order.Status, target))
            throw new BusinessRuleException($"Cannot change order status from {order.Status} to {target}.");

        await using var transaction = await uow.BeginTransactionAsync(ct);

        if (target == OrderStatus.Cancelled)
        {
            var products = await uow.Products.GetByIdsAsync(order.Items.Select(i => i.ProductId), ct);
            foreach (var item in order.Items)
                products.Single(p => p.Id == item.ProductId).IncreaseStock(item.Quantity);
        }

        order.Status = target;
        order.UpdatedAt = DateTime.UtcNow;

        try
        {
            await uow.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch (ConcurrencyException)
        {
            await transaction.RollbackAsync(ct);
            throw new ConflictException("Product stock changed while cancelling the order. Please retry.");
        }

        logger.LogInformation("Order {OrderId} moved to {Status}", orderId, target);
        return order.ToDto();
    }

    private static string GenerateOrderNumber() =>
        $"SS-{DateTime.UtcNow:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..8].ToUpperInvariant()}";
}
