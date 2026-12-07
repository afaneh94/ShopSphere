using OpenTelemetry.Exporter;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using ShopSphere.Services.Diagnostics;

namespace ShopSphere.Api.Observability;

public static class TelemetryExtensions
{
    /// <summary>
    /// Traces and metrics for ASP.NET Core, HttpClient, EF Core, the .NET runtime and ShopSphere's own
    /// business instruments. Nothing is exported unless an OTLP endpoint is configured
    /// (<c>OpenTelemetry:OtlpEndpoint</c> or the standard <c>OTEL_EXPORTER_OTLP_ENDPOINT</c>), so local
    /// runs and tests pay almost nothing for it.
    /// </summary>
    public static IServiceCollection AddShopSphereTelemetry(this IServiceCollection services, IConfiguration configuration)
    {
        var serviceName = configuration["OpenTelemetry:ServiceName"] ?? "shopsphere-api";
        var otlpEndpoint = configuration["OpenTelemetry:OtlpEndpoint"] ?? configuration["OTEL_EXPORTER_OTLP_ENDPOINT"];
        var exportEnabled = Uri.TryCreate(otlpEndpoint, UriKind.Absolute, out var endpoint);

        void ConfigureOtlp(OtlpExporterOptions o)
        {
            o.Endpoint = endpoint!;
            o.Protocol = OtlpExportProtocol.Grpc;
        }

        services.AddOpenTelemetry()
            .ConfigureResource(resource => resource
                .AddService(serviceName, serviceVersion: typeof(TelemetryExtensions).Assembly.GetName().Version?.ToString()))
            .WithTracing(tracing =>
            {
                tracing
                    .AddSource(ShopSphereTelemetry.Name)
                    .AddAspNetCoreInstrumentation(o =>
                        o.Filter = http => !http.Request.Path.StartsWithSegments("/health"))
                    .AddHttpClientInstrumentation()
                    .AddEntityFrameworkCoreInstrumentation();
                if (exportEnabled) tracing.AddOtlpExporter(ConfigureOtlp);
            })
            .WithMetrics(metrics =>
            {
                metrics
                    .AddMeter(ShopSphereTelemetry.Name)
                    .AddAspNetCoreInstrumentation()
                    .AddHttpClientInstrumentation()
                    .AddRuntimeInstrumentation();
                if (exportEnabled) metrics.AddOtlpExporter(ConfigureOtlp);
            });

        return services;
    }
}
