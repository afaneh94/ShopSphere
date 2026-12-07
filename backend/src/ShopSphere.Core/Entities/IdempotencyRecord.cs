namespace ShopSphere.Core.Entities;

/// <summary>
/// Remembers the outcome of a POST made with an <c>Idempotency-Key</c>, scoped per user, so a retried
/// request (double click, network timeout, client retry) returns the original result instead of
/// placing a second order.
/// </summary>
public class IdempotencyRecord
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public string Key { get; set; } = string.Empty;

    /// <summary>SHA-256 of the request body; the same key with a different body is a client bug (422).</summary>
    public string RequestHash { get; set; } = string.Empty;

    public int? OrderId { get; set; }

    /// <summary>Serialized response returned to the first caller, replayed verbatim on retries.</summary>
    public string? ResponseBody { get; set; }

    public DateTime CreatedAt { get; set; }
}
