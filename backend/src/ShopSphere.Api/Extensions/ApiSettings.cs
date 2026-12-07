using System.ComponentModel.DataAnnotations;

namespace ShopSphere.Api.Extensions;

public sealed class CorsSettings
{
    public const string SectionName = "Cors";

    [Required, MinLength(1)]
    public string[] AllowedOrigins { get; init; } = [];
}

public sealed class RateLimitingSettings
{
    public const string SectionName = "RateLimiting";

    /// <summary>Requests per minute per client IP for the anonymous auth endpoints.</summary>
    [Range(1, 10_000)]
    public int AuthPermitLimit { get; init; } = 10;
}
