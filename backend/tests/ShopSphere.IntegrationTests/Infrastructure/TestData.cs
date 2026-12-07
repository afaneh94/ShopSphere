using Microsoft.Extensions.DependencyInjection;
using ShopSphere.Core.Entities;
using ShopSphere.Core.Enums;
using ShopSphere.Core.Interfaces.Services;
using ShopSphere.Data;

namespace ShopSphere.IntegrationTests.Infrastructure;

/// <summary>Small, fully known baseline so assertions can use exact numbers.</summary>
public sealed record TestData(
    int AdminId,
    int AliceId,
    int BobId,
    int ElectronicsId,
    int BooksId,
    int LaptopId,
    int MouseId,
    int NovelId,
    int LastUnitId,
    int RetiredId)
{
    public const string Password = "Passw0rd!";
    public const string AdminEmail = "admin@test.local";
    public const string AliceEmail = "alice@test.local";
    public const string BobEmail = "bob@test.local";

    public static async Task<TestData> SeedAsync(IServiceProvider services)
    {
        var db = services.GetRequiredService<ShopSphereDbContext>();
        var hasher = services.GetRequiredService<IPasswordHasher>();
        var hash = hasher.Hash(Password);

        var admin = new User { Email = AdminEmail, FullName = "Admin", PasswordHash = hash, Role = UserRole.Admin };
        var alice = new User { Email = AliceEmail, FullName = "Alice", PasswordHash = hash };
        var bob = new User { Email = BobEmail, FullName = "Bob", PasswordHash = hash };

        var electronics = new Category { Name = "Electronics", Slug = "electronics" };
        var books = new Category { Name = "Books", Slug = "books" };

        var created = DateTime.UtcNow.AddDays(-10);
        Product NewProduct(string name, Category category, decimal price, int stock, int ageDays, bool active = true) => new()
        {
            Name = name, Slug = name.ToLowerInvariant().Replace(' ', '-'), Description = $"{name} description",
            Price = price, Stock = stock, ImageUrl = "https://img.test/x.png", Category = category,
            IsActive = active, CreatedAt = created.AddDays(ageDays)
        };

        var laptop = NewProduct("Laptop", electronics, 1000m, 10, 1);
        var mouse = NewProduct("Wireless Mouse", electronics, 25m, 100, 2);
        var novel = NewProduct("Mystery Novel", books, 15m, 50, 3);
        var lastUnit = NewProduct("Limited Edition", books, 99m, 1, 4);
        var retired = NewProduct("Retired Gadget", electronics, 5m, 10, 5, active: false);

        db.AddRange(admin, alice, bob, electronics, books, laptop, mouse, novel, lastUnit, retired);
        await db.SaveChangesAsync();

        return new TestData(admin.Id, alice.Id, bob.Id, electronics.Id, books.Id,
            laptop.Id, mouse.Id, novel.Id, lastUnit.Id, retired.Id);
    }
}
