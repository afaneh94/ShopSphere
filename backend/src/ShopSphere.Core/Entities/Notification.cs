namespace ShopSphere.Core.Entities;

/// <summary>In-app notification shown to a customer, produced by an outbox handler.</summary>
public class Notification
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public User? User { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }

    /// <summary>
    /// The outbox message that produced this notification. Unique per user, which makes the handler
    /// idempotent under at-least-once delivery.
    /// </summary>
    public Guid SourceMessageId { get; set; }
}
