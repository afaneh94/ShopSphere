using System.Diagnostics;
using ShopSphere.Api.Middleware;

namespace ShopSphere.Api.Extensions;

public static class ProblemDetailsExtensions
{
    /// <summary>
    /// Every error response (exceptions, model validation, 401/403/404/429 from status code pages) is an
    /// RFC 9457 problem document carrying the W3C <c>traceId</c> and the request's <c>correlationId</c>, so a
    /// user-reported error can be found in logs and traces without guesswork.
    /// </summary>
    public static IServiceCollection AddConsistentProblemDetails(this IServiceCollection services) =>
        services.AddProblemDetails(options => options.CustomizeProblemDetails = ctx =>
        {
            var http = ctx.HttpContext;
            ctx.ProblemDetails.Instance ??= http.Request.Path;
            ctx.ProblemDetails.Extensions["traceId"] = Activity.Current?.Id ?? http.TraceIdentifier;

            if (CorrelationIdMiddleware.Get(http) is { } correlationId)
                ctx.ProblemDetails.Extensions["correlationId"] = correlationId;
        });
}
