using ShopSphere.Core.Domain;
using ShopSphere.Core.Enums;

namespace ShopSphere.Tests.Domain;

public class OrderStatusTransitionsTests
{
    [Theory]
    [InlineData(OrderStatus.Pending, OrderStatus.Paid)]
    [InlineData(OrderStatus.Pending, OrderStatus.Cancelled)]
    [InlineData(OrderStatus.Paid, OrderStatus.Shipped)]
    [InlineData(OrderStatus.Paid, OrderStatus.Cancelled)]
    [InlineData(OrderStatus.Shipped, OrderStatus.Delivered)]
    public void CanTransition_AllowsLifecycleSteps(OrderStatus from, OrderStatus to) =>
        Assert.True(OrderStatusTransitions.CanTransition(from, to));

    [Theory]
    [InlineData(OrderStatus.Pending, OrderStatus.Shipped)]   // cannot skip payment
    [InlineData(OrderStatus.Shipped, OrderStatus.Cancelled)] // too late to cancel
    [InlineData(OrderStatus.Delivered, OrderStatus.Pending)] // terminal
    [InlineData(OrderStatus.Cancelled, OrderStatus.Paid)]    // terminal
    [InlineData(OrderStatus.Paid, OrderStatus.Paid)]         // no-op is not a transition
    public void CanTransition_RejectsInvalidSteps(OrderStatus from, OrderStatus to) =>
        Assert.False(OrderStatusTransitions.CanTransition(from, to));
}
