using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace ShopSphere.Data;

/// <summary>Used by the dotnet-ef CLI so migrations don't need to boot the API host.</summary>
public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<ShopSphereDbContext>
{
    public ShopSphereDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("SHOPSPHERE_CONNECTION")
            ?? @"Server=(localdb)\MSSQLLocalDB;Database=ShopSphereDb;Trusted_Connection=True;TrustServerCertificate=True";

        var options = new DbContextOptionsBuilder<ShopSphereDbContext>()
            .UseSqlServer(connectionString)
            .Options;
        return new ShopSphereDbContext(options);
    }
}
