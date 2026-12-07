namespace ShopSphere.Api.Middleware;

/// <summary>
/// Baseline response hardening for a JSON API. The API never serves HTML (Swagger UI aside, which is
/// Development-only), so the CSP can be "deny everything".
/// </summary>
public sealed class SecurityHeadersMiddleware(RequestDelegate next)
{
    private const string ApiContentSecurityPolicy = "default-src 'none'; frame-ancestors 'none'";

    public Task InvokeAsync(HttpContext context)
    {
        context.Response.OnStarting(() =>
        {
            var headers = context.Response.Headers;
            headers.XContentTypeOptions = "nosniff";
            headers.XFrameOptions = "DENY";
            headers["Referrer-Policy"] = "no-referrer";
            headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=(), payment=()";
            headers["Cross-Origin-Opener-Policy"] = "same-origin";

            // Swagger UI needs inline scripts and styles; everything else gets the strict policy.
            if (!context.Request.Path.StartsWithSegments("/swagger"))
                headers.ContentSecurityPolicy = ApiContentSecurityPolicy;

            return Task.CompletedTask;
        });

        return next(context);
    }
}
