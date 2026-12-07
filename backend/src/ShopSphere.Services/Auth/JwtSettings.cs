using System.ComponentModel.DataAnnotations;

namespace ShopSphere.Services.Auth;

/// <summary>Bound from the "Jwt" section and validated at startup (see AddJwtAuthentication).</summary>
public sealed class JwtSettings
{
    public const string SectionName = "Jwt";

    [Required]
    public string Issuer { get; init; } = "ShopSphere";

    [Required]
    public string Audience { get; init; } = "ShopSphere.Client";

    /// <summary>HMAC-SHA256 key. Supplied via user-secrets or environment variables, never committed.</summary>
    [Required]
    public string SigningKey { get; init; } = string.Empty;

    /// <summary>Access tokens are short-lived; a refresh token renews them.</summary>
    [Range(1, 60)]
    public int AccessTokenMinutes { get; init; } = 15;

    /// <summary>Sliding lifetime of a refresh token; every rotation starts a new window.</summary>
    [Range(1, 90)]
    public int RefreshTokenDays { get; init; } = 7;
}
