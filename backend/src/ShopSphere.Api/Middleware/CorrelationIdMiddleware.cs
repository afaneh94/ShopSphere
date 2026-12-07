using System.Diagnostics;
using Serilog.Context;

namespace ShopSphere.Api.Middleware;

/// <summary>
/// Accepts an incoming <c>X-Correlation-ID</c> (or creates one from the W3C trace id), echoes it on the
/// response and pushes it into the Serilog log context so every log line of the request carries it.
/// </summary>
public sealed class CorrelationIdMiddleware(RequestDelegate next)
{
    public const string HeaderName = "X-Correlation-ID";
    private const int MaxLength = 64;

    public async Task InvokeAsync(HttpContext context)
    {
        var correlationId = Sanitize(context.Request.Headers[HeaderName].FirstOrDefault())
                            ?? Activity.Current?.TraceId.ToHexString()
                            ?? context.TraceIdentifier;

        context.Items[HeaderName] = correlationId;
        Activity.Current?.SetTag("correlation.id", correlationId);
        context.Response.OnStarting(() =>
        {
            context.Response.Headers[HeaderName] = correlationId;
            return Task.CompletedTask;
        });

        using (LogContext.PushProperty("CorrelationId", correlationId))
        {
            await next(context);
        }
    }

    public static string? Get(HttpContext context) => context.Items[HeaderName] as string;

    /// <summary>Client-supplied ids end up in logs and headers: accept only short, printable, header-safe values.</summary>
    private static string? Sanitize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > MaxLength) return null;
        foreach (var c in value)
        {
            if (!(char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.' or ':')) return null;
        }
        return value;
    }
}
