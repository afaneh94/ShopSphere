using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using ShopSphere.Core.Entities;
using ShopSphere.Core.Enums;
using ShopSphere.Data;

namespace ShopSphere.Tests.Infrastructure;

/// <summary>
/// Isolated EF Core InMemory database per test. Each call to <see cref="CreateContext"/> returns a fresh
/// context over the same store, which lets tests assert on persisted state rather than tracked entities.
/// </summary>
public sealed class TestDatabase
{
    private readonly DbContextOptions<ShopSphereDbContext> _options;

    public TestDatabase()
    {
        _options = new DbContextOptionsBuilder<ShopSphereDbContext>()
            .UseInMemoryDatabase($"ShopSphereTests-{Guid.NewGuid()}")
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;
    }

    public ShopSphereDbContext CreateContext() => new(_options);

    public SeededData Seed()
    {
        using var db = CreateContext();
        var customer = new User { Email = "customer@test.local", FullName = "Test Customer", PasswordHash = "x", Role = UserRole.Customer };
        var other = new User { Email = "other@test.local", FullName = "Other Customer", PasswordHash = "x", Role = UserRole.Customer };
        var category = new Category { Name = "Gadgets", Slug = "gadgets" };
        var phone = new Product { Name = "Phone", Slug = "phone", Description = "d", Price = 500m, Stock = 5, ImageUrl = "https://img/1", Category = category };
        var cable = new Product { Name = "Cable", Slug = "cable", Description = "d", Price = 9.99m, Stock = 100, ImageUrl = "https://img/2", Category = category };
        var retired = new Product { Name = "Retired", Slug = "retired", Description = "d", Price = 1m, Stock = 10, ImageUrl = "https://img/3", Category = category, IsActive = false };

        db.AddRange(customer, other, category, phone, cable, retired);
        db.SaveChanges();
        return new SeededData(customer.Id, other.Id, phone.Id, cable.Id, retired.Id);
    }
}

public sealed record SeededData(int CustomerId, int OtherCustomerId, int PhoneId, int CableId, int RetiredProductId);
