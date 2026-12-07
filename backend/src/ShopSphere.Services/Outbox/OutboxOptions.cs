using System.ComponentModel.DataAnnotations;

namespace ShopSphere.Services.Outbox;

public sealed class OutboxOptions
{
    public const string SectionName = "Outbox";

    /// <summary>Turns the background dispatcher on/off (tests drive the dispatcher directly).</summary>
    public bool Enabled { get; init; } = true;

    [Range(typeof(TimeSpan), "00:00:00.100", "00:10:00")]
    public TimeSpan PollingInterval { get; init; } = TimeSpan.FromSeconds(5);

    [Range(1, 500)]
    public int BatchSize { get; init; } = 20;

    /// <summary>After this many failed attempts a message is parked (dead-lettered) for manual inspection.</summary>
    [Range(1, 50)]
    public int MaxAttempts { get; init; } = 5;

    /// <summary>How long a claimed message is reserved for the dispatcher that claimed it.</summary>
    [Range(typeof(TimeSpan), "00:00:05", "01:00:00")]
    public TimeSpan LeaseDuration { get; init; } = TimeSpan.FromMinutes(1);
}
