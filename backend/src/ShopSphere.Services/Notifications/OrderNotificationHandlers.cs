using System.Globalization;
using Microsoft.Extensions.Logging;
using ShopSphere.Core.Entities;
using ShopSphere.Core.Events;
using ShopSphere.Core.Interfaces;
using ShopSphere.Services.Outbox;
using static ShopSphere.Services.Notifications.Formats;

namespace ShopSphere.Services.Notifications;

internal static class Formats
{
    /// <summary>Prices are USD throughout the demo store.</summary>
    public static readonly CultureInfo Usd = CultureInfo.GetCultureInfo("en-US");
}

/// <summary>Stand-in for a real email provider: writes the email to the log.</summary>
public interface IEmailSender
{
    Task SendAsync(string to, string subject, string body, CancellationToken ct);
}

public sealed class LoggingEmailSender(ILogger<LoggingEmailSender> logger) : IEmailSender
{
    public Task SendAsync(string to, string subject, string body, CancellationToken ct)
    {
        logger.LogInformation("Simulated email to {Recipient}: {Subject} | {Body}", to, subject, body);
        return Task.CompletedTask;
    }
}

public sealed class OrderPlacedEmailHandler(IEmailSender email)
    : OutboxMessageHandler<OrderPlaced>(OrderEventTypes.OrderPlaced)
{
    protected override Task HandleAsync(OrderPlaced e, OutboxMessage message, CancellationToken ct) =>
        email.SendAsync(e.CustomerEmail, $"Order {e.OrderNumber} received",
            string.Create(Usd, $"Thanks for your order of {e.ItemCount} item(s), total {e.TotalAmount:C}."), ct);
}

public sealed class OrderStatusChangedEmailHandler(IEmailSender email)
    : OutboxMessageHandler<OrderStatusChanged>(OrderEventTypes.OrderStatusChanged)
{
    protected override Task HandleAsync(OrderStatusChanged e, OutboxMessage message, CancellationToken ct) =>
        email.SendAsync(e.CustomerEmail, $"Order {e.OrderNumber} is now {e.NewStatus}",
            e.Reason ?? $"Your order moved from {e.PreviousStatus} to {e.NewStatus}.", ct);
}

/// <summary>Shared logic for in-app notifications: idempotent per (message, user).</summary>
public abstract class InAppNotificationHandler<TEvent>(string eventType, IUnitOfWork uow, TimeProvider clock)
    : OutboxMessageHandler<TEvent>(eventType)
{
    protected async Task NotifyAsync(int userId, string title, string text, OutboxMessage message, CancellationToken ct)
    {
        if (await uow.Notifications.ExistsForMessageAsync(message.Id, userId, ct)) return;

        // Saved by the dispatcher together with ProcessedAt, in the same SaveChanges.
        uow.Notifications.Add(new Notification
        {
            UserId = userId,
            Title = title,
            Message = text,
            CreatedAt = clock.GetUtcNow().UtcDateTime,
            SourceMessageId = message.Id
        });
    }
}

public sealed class OrderPlacedInAppHandler(IUnitOfWork uow, TimeProvider clock)
    : InAppNotificationHandler<OrderPlaced>(OrderEventTypes.OrderPlaced, uow, clock)
{
    protected override Task HandleAsync(OrderPlaced e, OutboxMessage message, CancellationToken ct) =>
        NotifyAsync(e.UserId, "Order placed",
            string.Create(Usd, $"We received order {e.OrderNumber} ({e.TotalAmount:C})."), message, ct);
}

public sealed class OrderStatusChangedInAppHandler(IUnitOfWork uow, TimeProvider clock)
    : InAppNotificationHandler<OrderStatusChanged>(OrderEventTypes.OrderStatusChanged, uow, clock)
{
    protected override Task HandleAsync(OrderStatusChanged e, OutboxMessage message, CancellationToken ct) =>
        NotifyAsync(e.UserId, $"Order {e.NewStatus.ToLowerInvariant()}",
            e.Reason ?? $"Order {e.OrderNumber} is now {e.NewStatus}.", message, ct);
}
