using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using ShopSphere.Core.DTOs;
using ShopSphere.Core.Entities;
using ShopSphere.Core.Enums;
using ShopSphere.Core.Exceptions;
using ShopSphere.Core.Interfaces;
using ShopSphere.Core.Interfaces.Repositories;
using ShopSphere.Data;
using ShopSphere.Services.Carts;
using ShopSphere.Services.Orders;
using ShopSphere.Tests.Infrastructure;

namespace ShopSphere.Tests.Services;

public class OrderServiceTests
{
    private static readonly CheckoutRequest Address = new("Test Customer", "1 Test Street", "Testville", "12345", "Testland");

    private readonly TestDatabase _db = new();
    private readonly SeededData _seed;

    public OrderServiceTests() => _seed = _db.Seed();

    private static string NewKey() => Guid.NewGuid().ToString();

    private OrderService CreateOrderService() =>
        new(new UnitOfWork(_db.CreateContext()), TestCache.Create(), TestTelemetry.Create(), TimeProvider.System, NullLogger<OrderService>.Instance);

    private Task AddToCart(int productId, int quantity, int? userId = null) =>
        new CartService(new UnitOfWork(_db.CreateContext()))
            .AddItemAsync(userId ?? _seed.CustomerId, new AddCartItemRequest(productId, quantity));

    [Fact]
    public async Task Checkout_CreatesOrder_DecrementsStock_AndClearsCart()
    {
        await AddToCart(_seed.PhoneId, 2);
        await AddToCart(_seed.CableId, 3);

        var order = (await CreateOrderService().CheckoutAsync(_seed.CustomerId, NewKey(), Address)).Order;

        Assert.Equal("Pending", order.Status);
        Assert.Equal(2 * 500m + 3 * 9.99m, order.TotalAmount);
        Assert.Equal(2, order.Items.Count);

        await using var verify = _db.CreateContext();
        Assert.Equal(3, (await verify.Products.FindAsync(_seed.PhoneId))!.Stock);
        Assert.Equal(97, (await verify.Products.FindAsync(_seed.CableId))!.Stock);
        Assert.Empty(await verify.CartItems.ToListAsync());
    }

    [Fact]
    public async Task Checkout_SnapshotsUnitPrice_SoLaterPriceChangesDoNotAffectOrder()
    {
        await AddToCart(_seed.PhoneId, 1);
        var order = (await CreateOrderService().CheckoutAsync(_seed.CustomerId, NewKey(), Address)).Order;

        await using (var db = _db.CreateContext())
        {
            (await db.Products.FindAsync(_seed.PhoneId))!.Price = 999m;
            await db.SaveChangesAsync();
        }

        var reloaded = await CreateOrderService().GetByIdAsync(order.Id, _seed.CustomerId, isAdmin: false);
        Assert.Equal(500m, Assert.Single(reloaded.Items).UnitPrice);
        Assert.Equal(500m, reloaded.TotalAmount);
    }

    [Fact]
    public async Task Checkout_WithEmptyCart_Throws()
    {
        await Assert.ThrowsAsync<BusinessRuleException>(() => CreateOrderService().CheckoutAsync(_seed.CustomerId, NewKey(), Address));
    }

    [Fact]
    public async Task Checkout_WhenStockDroppedBelowCartQuantity_FailsWithoutChangingAnyStock()
    {
        await AddToCart(_seed.CableId, 2);
        await AddToCart(_seed.PhoneId, 4);
        await using (var db = _db.CreateContext())
        {
            (await db.Products.FindAsync(_seed.PhoneId))!.Stock = 1; // someone else bought most of them
            await db.SaveChangesAsync();
        }

        await Assert.ThrowsAsync<BusinessRuleException>(() => CreateOrderService().CheckoutAsync(_seed.CustomerId, NewKey(), Address));

        await using var verify = _db.CreateContext();
        Assert.Equal(100, (await verify.Products.FindAsync(_seed.CableId))!.Stock);
        Assert.Equal(1, (await verify.Products.FindAsync(_seed.PhoneId))!.Stock);
        Assert.Empty(await verify.Orders.ToListAsync());
    }

    [Fact]
    public async Task Checkout_OnConcurrencyConflict_RollsBack_AndThrowsConflict()
    {
        var product = new Product { Id = 1, Name = "Phone", Price = 10m, Stock = 5 };
        var cart = new Cart { UserId = 7, Items = { new CartItem { ProductId = 1, Product = product, Quantity = 1 } } };

        var transaction = new Mock<IUnitOfWorkTransaction>();
        var carts = new Mock<ICartRepository>();
        carts.Setup(r => r.GetByUserIdAsync(7, It.IsAny<CancellationToken>())).ReturnsAsync(cart);

        var uow = new Mock<IUnitOfWork>();
        uow.SetupGet(u => u.Carts).Returns(carts.Object);
        uow.SetupGet(u => u.Orders).Returns(Mock.Of<IOrderRepository>());
        var users = new Mock<IUserRepository>();
        users.Setup(r => r.GetByIdAsync(7, It.IsAny<CancellationToken>())).ReturnsAsync(new User { Id = 7, Email = "u@test.local" });
        uow.SetupGet(u => u.Users).Returns(users.Object);
        uow.SetupGet(u => u.Outbox).Returns(Mock.Of<IOutboxRepository>());
        uow.SetupGet(u => u.IdempotencyRecords).Returns(Mock.Of<IIdempotencyRepository>());
        uow.Setup(u => u.BeginTransactionAsync(It.IsAny<CancellationToken>())).ReturnsAsync(transaction.Object);
        uow.SetupSequence(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()))
           .ReturnsAsync(1) // idempotency key claimed
           .ThrowsAsync(new ConcurrencyException("rowversion mismatch")); // stock update loses the race

        var service = new OrderService(uow.Object, TestCache.Create(), TestTelemetry.Create(), TimeProvider.System, NullLogger<OrderService>.Instance);

        await Assert.ThrowsAsync<ConflictException>(() => service.CheckoutAsync(7, NewKey(), Address));
        transaction.Verify(t => t.RollbackAsync(It.IsAny<CancellationToken>()), Times.Once);
        transaction.Verify(t => t.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task UpdateStatus_Cancel_RestoresStock()
    {
        await AddToCart(_seed.PhoneId, 3);
        var order = (await CreateOrderService().CheckoutAsync(_seed.CustomerId, NewKey(), Address)).Order;

        var cancelled = await CreateOrderService().UpdateStatusAsync(order.Id, new UpdateOrderStatusRequest(OrderStatus.Cancelled));

        Assert.Equal("Cancelled", cancelled.Status);
        Assert.Empty(cancelled.AllowedNextStatuses);
        await using var verify = _db.CreateContext();
        Assert.Equal(5, (await verify.Products.FindAsync(_seed.PhoneId))!.Stock);
    }

    [Fact]
    public async Task UpdateStatus_FollowsLifecycle_AndRejectsInvalidTransition()
    {
        await AddToCart(_seed.CableId, 1);
        var order = (await CreateOrderService().CheckoutAsync(_seed.CustomerId, NewKey(), Address)).Order;

        await CreateOrderService().UpdateStatusAsync(order.Id, new UpdateOrderStatusRequest(OrderStatus.Paid));
        var shipped = await CreateOrderService().UpdateStatusAsync(order.Id, new UpdateOrderStatusRequest(OrderStatus.Shipped));
        Assert.Equal("Shipped", shipped.Status);

        await Assert.ThrowsAsync<BusinessRuleException>(() =>
            CreateOrderService().UpdateStatusAsync(order.Id, new UpdateOrderStatusRequest(OrderStatus.Cancelled)));
    }

    [Fact]
    public async Task GetById_OtherCustomersOrder_IsNotFound_ButAdminCanSeeIt()
    {
        await AddToCart(_seed.CableId, 1);
        var order = (await CreateOrderService().CheckoutAsync(_seed.CustomerId, NewKey(), Address)).Order;

        await Assert.ThrowsAsync<NotFoundException>(() =>
            CreateOrderService().GetByIdAsync(order.Id, _seed.OtherCustomerId, isAdmin: false));

        var asAdmin = await CreateOrderService().GetByIdAsync(order.Id, requesterId: 999, isAdmin: true);
        Assert.Equal(order.OrderNumber, asAdmin.OrderNumber);
    }

    [Fact]
    public async Task GetOrders_ForCustomer_ReturnsOnlyOwnOrders()
    {
        await AddToCart(_seed.CableId, 1);
        await CreateOrderService().CheckoutAsync(_seed.CustomerId, NewKey(), Address);
        await AddToCart(_seed.CableId, 1, _seed.OtherCustomerId);
        await CreateOrderService().CheckoutAsync(_seed.OtherCustomerId, NewKey(), Address);

        var mine = await CreateOrderService().GetOrdersAsync(new OrderQueryParameters(), _seed.CustomerId);
        var all = await CreateOrderService().GetOrdersAsync(new OrderQueryParameters(), userId: null);

        Assert.Equal(1, mine.TotalCount);
        Assert.Equal(2, all.TotalCount);
    }

    [Fact]
    public async Task Checkout_RetriedWithSameKey_ReplaysOriginalOrder_WithoutChargingStockTwice()
    {
        await AddToCart(_seed.PhoneId, 2);
        var key = NewKey();

        var first = await CreateOrderService().CheckoutAsync(_seed.CustomerId, key, Address);
        var retry = await CreateOrderService().CheckoutAsync(_seed.CustomerId, key, Address);

        Assert.False(first.Replayed);
        Assert.True(retry.Replayed);
        Assert.Equal(first.Order.Id, retry.Order.Id);
        Assert.Equal(first.Order.OrderNumber, retry.Order.OrderNumber);

        await using var verify = _db.CreateContext();
        Assert.Single(verify.Orders);
        Assert.Equal(3, (await verify.Products.FindAsync(_seed.PhoneId))!.Stock);
    }

    [Fact]
    public async Task Checkout_DuplicateThatCommittedAfterOurLookup_IsReplayed_NotReportedAsEmptyCart()
    {
        // The first request completes for real, leaving its idempotency record and an empty cart.
        await AddToCart(_seed.PhoneId, 1);
        var key = NewKey();
        var original = await CreateOrderService().CheckoutAsync(_seed.CustomerId, key, Address);
        await using var verify = _db.CreateContext();
        var record = await verify.IdempotencyRecords.SingleAsync();

        // The duplicate's first lookup ran before that commit (null); it then reads the now-empty cart.
        var records = new Mock<IIdempotencyRepository>();
        records.SetupSequence(r => r.FindAsync(_seed.CustomerId, key, It.IsAny<CancellationToken>()))
               .ReturnsAsync((IdempotencyRecord?)null)
               .ReturnsAsync(record);
        var carts = new Mock<ICartRepository>();
        carts.Setup(r => r.GetByUserIdAsync(_seed.CustomerId, It.IsAny<CancellationToken>())).ReturnsAsync(new Cart { UserId = _seed.CustomerId });
        var uow = new Mock<IUnitOfWork>();
        uow.SetupGet(u => u.IdempotencyRecords).Returns(records.Object);
        uow.SetupGet(u => u.Carts).Returns(carts.Object);
        var service = new OrderService(uow.Object, TestCache.Create(), TestTelemetry.Create(), TimeProvider.System, NullLogger<OrderService>.Instance);

        var duplicate = await service.CheckoutAsync(_seed.CustomerId, key, Address);

        Assert.True(duplicate.Replayed);
        Assert.Equal(original.Order.Id, duplicate.Order.Id);
    }

    [Fact]
    public async Task Checkout_SameKeyDifferentPayload_IsRejected()
    {
        await AddToCart(_seed.PhoneId, 1);
        var key = NewKey();
        await CreateOrderService().CheckoutAsync(_seed.CustomerId, key, Address);

        await Assert.ThrowsAsync<IdempotencyKeyReusedException>(() =>
            CreateOrderService().CheckoutAsync(_seed.CustomerId, key, Address with { City = "Elsewhere" }));
    }

    [Fact]
    public async Task Checkout_WritesOrderPlacedOutboxMessage_InSameSave()
    {
        await AddToCart(_seed.CableId, 1);
        var order = (await CreateOrderService().CheckoutAsync(_seed.CustomerId, NewKey(), Address)).Order;

        await using var verify = _db.CreateContext();
        var message = Assert.Single(verify.OutboxMessages);
        Assert.Equal(Core.Events.OrderEventTypes.OrderPlaced, message.Type);
        Assert.Equal(order.Id, message.Deserialize<Core.Events.OrderPlaced>().OrderId);
        Assert.Null(message.ProcessedAt);
    }

    [Fact]
    public async Task ExpireIfUnpaid_CancelsOldPendingOrder_RestoresStock_AndRecordsEvent()
    {
        await AddToCart(_seed.PhoneId, 2);
        var order = (await CreateOrderService().CheckoutAsync(_seed.CustomerId, NewKey(), Address)).Order;

        var expired = await CreateOrderService().ExpireIfUnpaidAsync(order.Id, cutoff: DateTime.UtcNow.AddMinutes(1));

        Assert.True(expired);
        await using var verify = _db.CreateContext();
        Assert.Equal(OrderStatus.Cancelled, (await verify.Orders.FindAsync(order.Id))!.Status);
        Assert.Equal(5, (await verify.Products.FindAsync(_seed.PhoneId))!.Stock);
        Assert.Contains(verify.OutboxMessages, m => m.Type == Core.Events.OrderEventTypes.OrderStatusChanged);
    }

    [Fact]
    public async Task ExpireIfUnpaid_LeavesRecentOrPaidOrdersAlone()
    {
        await AddToCart(_seed.PhoneId, 1);
        var order = (await CreateOrderService().CheckoutAsync(_seed.CustomerId, NewKey(), Address)).Order;

        Assert.False(await CreateOrderService().ExpireIfUnpaidAsync(order.Id, cutoff: DateTime.UtcNow.AddHours(-1)));

        await CreateOrderService().UpdateStatusAsync(order.Id, new UpdateOrderStatusRequest(OrderStatus.Paid));
        Assert.False(await CreateOrderService().ExpireIfUnpaidAsync(order.Id, cutoff: DateTime.UtcNow.AddMinutes(1)));
    }
}
