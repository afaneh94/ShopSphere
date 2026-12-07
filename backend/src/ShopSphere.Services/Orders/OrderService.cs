using System.Diagnostics;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using ShopSphere.Core.Common;
using ShopSphere.Core.Domain;
using ShopSphere.Core.DTOs;
using ShopSphere.Core.Entities;
using ShopSphere.Core.Enums;
using ShopSphere.Core.Events;
using ShopSphere.Core.Exceptions;
using ShopSphere.Core.Interfaces;
using ShopSphere.Core.Interfaces.Services;
using ShopSphere.Services.Catalog;
using ShopSphere.Services.Diagnostics;
using ShopSphere.Services.Mapping;

namespace ShopSphere.Services.Orders;

public sealed class OrderService(
    IUnitOfWork uow,
    CatalogCache catalogCache,
    ShopSphereTelemetry telemetry,
    TimeProvider clock,
    ILogger<OrderService> logger) : IOrderService
{
    private static readonly JsonSerializerOptions ResponseJson = new(JsonSerializerDefaults.Web);

    /// <summary>
    /// Converts the user's cart into an order atomically: validates stock, decrements it, snapshots prices,
    /// clears the cart and records an <see cref="OrderPlaced"/> outbox message in one transaction. Concurrent
    /// purchases of the same product are detected via the Product rowversion and surface as
    /// <see cref="ConflictException"/> (HTTP 409). Payment is simulated: orders start as Pending.
    /// </summary>
    public async Task<CheckoutResult> CheckoutAsync(int userId, string idempotencyKey, CheckoutRequest request, CancellationToken ct = default)
    {
        var started = Stopwatch.GetTimestamp();
        var outcome = CheckoutOutcome.Rejected;
        try
        {
            var requestHash = CheckoutRequestHash.Compute(request);

            // Retry of a request that already completed: replay its response, do not touch the cart again.
            var existing = await uow.IdempotencyRecords.FindAsync(userId, idempotencyKey, ct);
            if (existing is not null)
            {
                outcome = CheckoutOutcome.Replayed;
                return Replay(existing, requestHash);
            }

            OrderDto order;
            try
            {
                order = await PlaceOrderAsync(userId, idempotencyKey, requestHash, request, ct);
            }
            catch (DuplicateKeyException)
            {
                // A concurrent request with the same key committed first (we blocked on its insert).
                existing = await uow.IdempotencyRecords.FindAsync(userId, idempotencyKey, ct)
                           ?? throw new ConflictException("A checkout with this Idempotency-Key is already in progress.");
                outcome = CheckoutOutcome.Replayed;
                return Replay(existing, requestHash);
            }
            catch (BusinessRuleException)
            {
                // A same-key duplicate may have committed between our first lookup and our cart read, so the cart
                // we saw was already empty. If so the order exists: replay it instead of reporting "cart is empty".
                existing = await uow.IdempotencyRecords.FindAsync(userId, idempotencyKey, ct);
                if (existing?.ResponseBody is null) throw;
                outcome = CheckoutOutcome.Replayed;
                return Replay(existing, requestHash);
            }

            outcome = CheckoutOutcome.Placed;
            telemetry.OrderPlaced(order.TotalAmount);
            return new CheckoutResult(order, Replayed: false);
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

    private CheckoutResult Replay(IdempotencyRecord record, string requestHash)
    {
        if (!string.Equals(record.RequestHash, requestHash, StringComparison.Ordinal))
            throw new IdempotencyKeyReusedException("This Idempotency-Key was already used for a different checkout request.");

        var order = JsonSerializer.Deserialize<OrderDto>(record.ResponseBody ?? string.Empty, ResponseJson)
                    ?? throw new InvalidOperationException($"Idempotency record {record.Id} has no stored response.");
        logger.LogInformation("Replayed checkout for key {IdempotencyKey} (order {OrderId})", record.Key, record.OrderId);
        return new CheckoutResult(order, Replayed: true);
    }

    private async Task<OrderDto> PlaceOrderAsync(int userId, string idempotencyKey, string requestHash, CheckoutRequest request, CancellationToken ct)
    {
        var cart = await uow.Carts.GetByUserIdAsync(userId, ct);
        if (cart is null || cart.Items.Count == 0)
            throw new BusinessRuleException("Your cart is empty.");

        var user = await uow.Users.GetByIdAsync(userId, ct) ?? throw NotFoundException.For("User", userId);
        var now = clock.GetUtcNow().UtcDateTime;

        await using var transaction = await uow.BeginTransactionAsync(ct);

        // Claim the key first: a concurrent duplicate blocks here and fails cleanly, before any stock is touched.
        var idempotency = new IdempotencyRecord { UserId = userId, Key = idempotencyKey, RequestHash = requestHash, CreatedAt = now };
        uow.IdempotencyRecords.Add(idempotency);
        await uow.SaveChangesAsync(ct);

        var order = new Order
        {
            OrderNumber = GenerateOrderNumber(now),
            UserId = userId,
            User = user,
            Status = OrderStatus.Pending,
            CreatedAt = now,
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
        cart.UpdatedAt = now;

        OrderDto response;
        try
        {
            await uow.SaveChangesAsync(ct); // assigns order.Id; the rowversion check on Products happens here

            uow.Outbox.Add(OutboxMessage.Create(OrderEventTypes.OrderPlaced,
                new OrderPlaced(order.Id, order.OrderNumber, userId, user.Email, order.TotalAmount,
                    order.Items.Sum(i => i.Quantity), now),
                now, Activity.Current?.Id));

            response = order.ToDto();
            idempotency.OrderId = order.Id;
            idempotency.ResponseBody = JsonSerializer.Serialize(response, ResponseJson);
            await uow.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch (ConcurrencyException ex)
        {
            await transaction.RollbackAsync(ct);
            logger.LogWarning(ex, "Checkout conflict for user {UserId}", userId);
            throw new ConflictException("Stock for one or more items changed while you were checking out. Please review your cart and try again.");
        }

        // Stock changed: drop the cached product details (best effort, after commit).
        await catalogCache.InvalidateProductsAsync(order.Items.Select(i => i.ProductId), ct);
        logger.LogInformation("Order {OrderNumber} created for user {UserId}, total {Total}", order.OrderNumber, userId, order.TotalAmount);
        return response;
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
        await ChangeStatusAsync(order, request.Status, reason: null, ct);
        return order.ToDto();
    }

    public Task<IReadOnlyList<int>> GetExpiredUnpaidOrderIdsAsync(DateTime cutoff, int take, CancellationToken ct = default) =>
        uow.Orders.GetPendingOrderIdsCreatedBeforeAsync(cutoff, take, ct);

    public async Task<bool> ExpireIfUnpaidAsync(int orderId, DateTime cutoff, CancellationToken ct = default)
    {
        var order = await uow.Orders.GetWithDetailsAsync(orderId, ct);

        // Re-check: an admin may have marked it Paid since the candidate list was read.
        if (order is null || order.Status != OrderStatus.Pending || order.CreatedAt >= cutoff) return false;

        await ChangeStatusAsync(order, OrderStatus.Cancelled,
            reason: $"Order {order.OrderNumber} was cancelled because payment was not received in time.", ct);
        telemetry.OrderExpired();
        return true;
    }

    /// <summary>
    /// The single path for every status change (admin action or automatic expiry): validates the transition,
    /// restores stock on cancellation and records an <see cref="OrderStatusChanged"/> outbox message, all in
    /// one transaction.
    /// </summary>
    private async Task ChangeStatusAsync(Order order, OrderStatus target, string? reason, CancellationToken ct)
    {
        var previous = order.Status;
        if (!OrderStatusTransitions.CanTransition(previous, target))
            throw new BusinessRuleException($"Cannot change order status from {previous} to {target}.");

        var now = clock.GetUtcNow().UtcDateTime;
        await using var transaction = await uow.BeginTransactionAsync(ct);

        if (target == OrderStatus.Cancelled)
        {
            var products = await uow.Products.GetByIdsAsync(order.Items.Select(i => i.ProductId), ct);
            foreach (var item in order.Items)
                products.Single(p => p.Id == item.ProductId).IncreaseStock(item.Quantity);
        }

        order.Status = target;
        order.UpdatedAt = now;
        uow.Outbox.Add(OutboxMessage.Create(OrderEventTypes.OrderStatusChanged,
            new OrderStatusChanged(order.Id, order.OrderNumber, order.UserId, order.User?.Email ?? string.Empty,
                previous.ToString(), target.ToString(), reason, now),
            now, Activity.Current?.Id));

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

        if (target == OrderStatus.Cancelled)
            await catalogCache.InvalidateProductsAsync(order.Items.Select(i => i.ProductId), ct);

        logger.LogInformation("Order {OrderId} moved from {PreviousStatus} to {Status}", order.Id, previous, target);
    }

    private static string GenerateOrderNumber(DateTime now) =>
        $"SS-{now:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..8].ToUpperInvariant()}";
}
