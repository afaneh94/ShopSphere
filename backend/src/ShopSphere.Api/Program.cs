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

builder.Services
    .AddDataLayer(builder.Configuration)
    .AddServiceLayer()
    .AddJwtAuthentication(builder.Configuration)
    .AddAuthRateLimiting(builder.Configuration)
    .AddFrontendCors(builder.Configuration)
    .AddSwaggerWithJwt()
    .AddShopSphereTelemetry(builder.Configuration);

builder.Services.AddControllers()
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddProblemDetails(options =>
    options.CustomizeProblemDetails = ctx => ctx.ProblemDetails.Extensions["traceId"] = ctx.HttpContext.TraceIdentifier);
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

var app = builder.Build();

app.UseMiddleware<CorrelationIdMiddleware>();
app.UseRequestLogging();
app.UseExceptionHandler();
app.UseStatusCodePages();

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
app.MapGet("/health", () => Results.Ok(new { status = "Healthy" })).ExcludeFromDescription();

await app.RunAsync();

// Exposed for WebApplicationFactory-based integration tests.
public partial class Program;
