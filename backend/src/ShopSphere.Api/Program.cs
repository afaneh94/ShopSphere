using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using ShopSphere.Api.Extensions;
using ShopSphere.Api.Middleware;
using ShopSphere.Api.Observability;
using ShopSphere.Data;
using ShopSphere.Data.Seed;
using ShopSphere.Services;

var builder = WebApplication.CreateBuilder(args);

builder.AddStructuredLogging();
builder.WebHost.ConfigureKestrel(o => o.AddServerHeader = false);

builder.Services
    .AddDataLayer(builder.Configuration)
    .AddServiceLayer()
    .AddJwtAuthentication(builder.Configuration)
    .AddAuthRateLimiting(builder.Configuration)
    .AddFrontendCors(builder.Configuration)
    .AddVersionedApi()
    .AddSwaggerWithJwt()
    .AddShopSphereTelemetry(builder.Configuration)
    .AddShopSphereHealthChecks();

builder.Services.AddControllers()
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddProblemDetails(options =>
    options.CustomizeProblemDetails = ctx => ctx.ProblemDetails.Extensions["traceId"] = ctx.HttpContext.TraceIdentifier);
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

var app = builder.Build();

app.UseMiddleware<CorrelationIdMiddleware>();
app.UseMiddleware<SecurityHeadersMiddleware>();
app.UseRequestLogging();
app.UseExceptionHandler();
app.UseStatusCodePages();

if (!app.Environment.IsDevelopment())
{
    // TLS terminates at the proxy in front of the API; HSTS is only sent on HTTPS responses.
    app.UseHsts();
}

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(o => o.DocumentTitle = "ShopSphere API");
}

if (app.Configuration.GetValue("Database:MigrateAndSeedOnStartup", false))
{
    await using var scope = app.Services.CreateAsyncScope();
    var db = scope.ServiceProvider.GetRequiredService<ShopSphereDbContext>();
    await db.Database.MigrateAsync();
    await scope.ServiceProvider.GetRequiredService<DbSeeder>().SeedAsync();
}

app.UseCors(ServiceCollectionExtensions.CorsPolicy);
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapShopSphereHealthChecks();

await app.RunAsync();

// Exposed for WebApplicationFactory-based integration tests.
public partial class Program;
