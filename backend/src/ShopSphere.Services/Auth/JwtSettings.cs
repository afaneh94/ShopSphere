namespace ShopSphere.Services.Auth;

public sealed class JwtSettings
{
    public const string SectionName = "Jwt";

    public string Issuer { get; init; } = "ShopSphere";
    public string Audience { get; init; } = "ShopSphere.Client";
    public string SigningKey { get; init; } = string.Empty;
    public int ExpiryMinutes { get; init; } = 120;
}
