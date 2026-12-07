using Microsoft.Net.Http.Headers;

namespace ShopSphere.Api.Extensions;

/// <summary>
/// Strong ETags derived from the SQL Server rowversion of a resource. The rowversion changes on every
/// UPDATE, so it is a precise validator for optimistic concurrency via <c>If-Match</c>.
/// </summary>
public static class ETags
{
    public static string FromRowVersion(string base64RowVersion) => $"\"{base64RowVersion}\"";

    /// <summary>
    /// Parses a single strong entity tag from an If-Match header. Weak tags and "*" are rejected because a
    /// lost-update check needs an exact version.
    /// </summary>
    public static bool TryParseIfMatch(string? headerValue, out byte[] rowVersion)
    {
        rowVersion = [];
        if (string.IsNullOrWhiteSpace(headerValue)
            || !EntityTagHeaderValue.TryParse(headerValue, out var tag)
            || tag.IsWeak
            || tag.Tag.Length < 3)
        {
            return false;
        }

        var raw = tag.Tag.Value![1..^1];
        var buffer = new byte[raw.Length];
        if (!Convert.TryFromBase64String(raw, buffer, out var written)) return false;

        rowVersion = buffer[..written];
        return true;
    }
}
