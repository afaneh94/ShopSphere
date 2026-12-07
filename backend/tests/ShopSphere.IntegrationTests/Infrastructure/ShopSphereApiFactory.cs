using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Respawn;
using ShopSphere.Data;
using ShopSphere.Services.Outbox;

namespace ShopSphere.IntegrationTests.Infrastructure;

/// <summary>
/// Hosts the real API in memory against a real SQL Server database that exists only for this test run:
/// created and migrated once (migrations include the reporting view and stored procedures), reset with
/// Respawn before every test, and dropped at the end.
/// </summary>
public sealed class ShopSphereApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string DefaultConnection =
        @"Server=(localdb)\MSSQLLocalDB;Integrated Security=true;TrustServerCertificate=True";

    private readonly string _databaseName = $"ShopSphere_IT_{Guid.NewGuid():N}";
    private Respawner? _respawner;

    public ShopSphereApiFactory()
    {
        var server = Environment.GetEnvironmentVariable("TEST_SQL_CONNECTION");
        ConnectionString = new SqlConnectionStringBuilder(string.IsNullOrWhiteSpace(server) ? DefaultConnection : server)
        {
            InitialCatalog = _databaseName
        }.ConnectionString;
    }

    public string ConnectionString { get; }

    /// <summary>Lets a test line up concurrent checkouts right before they write (see ConcurrencyTests).</summary>
    public SaveChangesBarrier CheckoutBarrier { get; } = new();

    public TestHandlerLog HandlerLog { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] = ConnectionString,
            ["Jwt:SigningKey"] = "integration-tests-signing-key-0123456789-abcdefghij",
            ["Database:MigrateAndSeedOnStartup"] = "false",
            ["RateLimiting:AuthPermitLimit"] = "10000",
            // Background loops are off: tests drive the dispatcher and the expiry sweep explicitly.
            ["Outbox:Enabled"] = "false",
            ["OrderExpiry:Enabled"] = "false",
            ["Serilog:MinimumLevel:Default"] = "Warning"
        }));

        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<IInterceptor>(CheckoutBarrier);
            services.AddSingleton(HandlerLog);
            services.AddScoped<IOutboxMessageHandler, CountingTestHandler>();
            services.AddScoped<IOutboxMessageHandler, FailingTestHandler>();
        });
    }

    public async Task InitializeAsync()
    {
        await using (var scope = Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<ShopSphereDbContext>().Database.MigrateAsync();
        }

        await using var connection = new SqlConnection(ConnectionString);
        await connection.OpenAsync();
        _respawner = await Respawner.CreateAsync(connection, new RespawnerOptions
        {
            DbAdapter = DbAdapter.SqlServer,
            TablesToIgnore = ["__EFMigrationsHistory"]
        });
    }

    /// <summary>Empties every table and inserts the baseline data set. Called before each test.</summary>
    public async Task<TestData> ResetAsync()
    {
        await using (var connection = new SqlConnection(ConnectionString))
        {
            await connection.OpenAsync();
            await _respawner!.ResetAsync(connection);
        }

        CheckoutBarrier.Disarm();
        HandlerLog.Clear();

        await using var scope = Services.CreateAsyncScope();
        return await TestData.SeedAsync(scope.ServiceProvider);
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await DisposeAsync();
        SqlConnection.ClearAllPools();

        var master = new SqlConnectionStringBuilder(ConnectionString) { InitialCatalog = "master", Pooling = false };
        await using var connection = new SqlConnection(master.ConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = $"""
            IF DB_ID(N'{_databaseName}') IS NOT NULL
            BEGIN
                ALTER DATABASE [{_databaseName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
                DROP DATABASE [{_databaseName}];
            END
            """;
        await command.ExecuteNonQueryAsync();
    }
}

[CollectionDefinition(Name)]
public sealed class ApiTestGroup : ICollectionFixture<ShopSphereApiFactory>
{
    public const string Name = "api";
}
