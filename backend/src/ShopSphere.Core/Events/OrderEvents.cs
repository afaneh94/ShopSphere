namespace ShopSphere.Core.Events;

/// <summary>Event names stored in OutboxMessages.Type. Bump the version suffix on breaking payload changes.</summary>
public static class OrderEventTypes
{
    public const string OrderPlaced = "order.placed.v1";
    public const string OrderStatusChanged = "order.status-changed.v1";
}

public sealed record OrderPlaced(
    int OrderId,
    string OrderNumber,
    int UserId,
    string CustomerEmail,
    decimal TotalAmount,
    int ItemCount,
    DateTime PlacedAt);

public sealed record OrderStatusChanged(
    int OrderId,
    string OrderNumber,
    int UserId,
    string CustomerEmail,
    string PreviousStatus,
    string NewStatus,
    string? Reason,
    DateTime ChangedAt);
