using System.Text;
using System.Text.RegularExpressions;

namespace ShopSphere.Core.Common;

public static partial class SlugHelper
{
    public static string Slugify(string value)
    {
        var lower = value.Trim().ToLowerInvariant();
        var cleaned = NonAlphaNumeric().Replace(lower, "-");
        return MultiDash().Replace(cleaned, "-").Trim('-');
    }

    [GeneratedRegex("[^a-z0-9]+")]
    private static partial Regex NonAlphaNumeric();

    [GeneratedRegex("-{2,}")]
    private static partial Regex MultiDash();
}
