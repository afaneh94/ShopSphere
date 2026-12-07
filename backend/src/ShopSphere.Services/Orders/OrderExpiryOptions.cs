using System.ComponentModel.DataAnnotations;

namespace ShopSphere.Services.Orders;

public sealed class OrderExpiryOptions
{
    public const string SectionName = "OrderExpiry";

    public bool Enabled { get; init; } = true;

    /// <summary>A Pending (unpaid) order older than this is cancelled and its stock released.</summary>
    [Range(typeof(TimeSpan), "00:01:00", "30.00:00:00")]
    public TimeSpan PendingTimeout { get; init; } = TimeSpan.FromHours(24);

    [Range(typeof(TimeSpan), "00:00:01", "1.00:00:00")]
    public TimeSpan SweepInterval { get; init; } = TimeSpan.FromMinutes(5);

    [Range(1, 1000)]
    public int BatchSize { get; init; } = 50;
}
