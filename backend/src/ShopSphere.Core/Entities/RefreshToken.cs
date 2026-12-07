namespace ShopSphere.Core.Entities;

/// <summary>
/// A long-lived credential that can be exchanged once for a new access token + refresh token pair.
/// Only a SHA-256 hash of the token is stored, so a database leak does not hand out sessions.
/// All tokens descending from one login share a <see cref="FamilyId"/>; presenting an already-rotated token
/// is treated as theft and revokes the whole family.
/// </summary>
public class RefreshToken
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public User? User { get; set; }

    /// <summary>Hex-encoded SHA-256 of the opaque token handed to the client.</summary>
    public string TokenHash { get; set; } = string.Empty;

    public Guid FamilyId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime ExpiresAt { get; set; }
    public DateTime? RevokedAt { get; set; }

    /// <summary>Why it was revoked: rotated, logout or reuse-detected.</summary>
    public string? RevokedReason { get; set; }

    /// <summary>Hash of the token that replaced this one during rotation (audit trail of the chain).</summary>
    public string? ReplacedByTokenHash { get; set; }

    public bool IsExpired(DateTime now) => ExpiresAt <= now;
}

public static class RefreshTokenRevocation
{
    public const string Rotated = "rotated";
    public const string Logout = "logout";
    public const string ReuseDetected = "reuse-detected";
}
