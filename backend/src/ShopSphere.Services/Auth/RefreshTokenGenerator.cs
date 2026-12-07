using System.Security.Cryptography;
using System.Text;
using System.Buffers.Text;

namespace ShopSphere.Services.Auth;

/// <summary>Opaque refresh tokens: 256 random bits, base64url for transport, SHA-256 hex for storage.</summary>
public static class RefreshTokenGenerator
{
    public static (string Token, string Hash) Create()
    {
        var token = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));
        return (token, Hash(token));
    }

    /// <summary>
    /// A plain (unsalted) hash is enough here: the input is 256 bits of randomness, so there is nothing to
    /// brute-force or look up in a rainbow table, and lookups stay a single indexed equality match.
    /// </summary>
    public static string Hash(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}
