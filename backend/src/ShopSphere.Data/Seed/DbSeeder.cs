using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using ShopSphere.Core.Common;
using ShopSphere.Core.Entities;
using ShopSphere.Core.Enums;
using ShopSphere.Core.Interfaces.Services;

namespace ShopSphere.Data.Seed;

/// <summary>Seeds demo users, catalog and historical orders. Intended for the Development environment only.</summary>
public class DbSeeder(ShopSphereDbContext db, IPasswordHasher passwordHasher, ILogger<DbSeeder> logger)
{
    public const string AdminEmail = "admin@shopsphere.dev";
    public const string CustomerEmail = "customer@shopsphere.dev";

    public async Task SeedAsync(CancellationToken ct = default)
    {
        if (await db.Users.AnyAsync(ct))
        {
            logger.LogInformation("Database already seeded; skipping.");
            return;
        }

        var users = CreateUsers();
        db.Users.AddRange(users);

        var categories = CatalogSeedData.Categories
            .Select(c => new Category { Name = c.Name, Slug = SlugHelper.Slugify(c.Name), Description = c.Description })
            .ToList();
        db.Categories.AddRange(categories);

        var createdBase = DateTime.UtcNow.AddDays(-60);
        var products = CatalogSeedData.Products
            .Select((p, index) =>
            {
                var slug = SlugHelper.Slugify(p.Name);
                return new Product
                {
                    Name = p.Name,
                    Slug = slug,
                    Description = p.Description,
                    Price = p.Price,
                    Stock = p.Stock,
                    ImageUrl = $"https://picsum.photos/seed/{slug}/400/300",
                    Category = categories.Single(c => c.Name == p.Category),
                    CreatedAt = createdBase.AddDays(index)
                };
            })
            .ToList();
        db.Products.AddRange(products);
        await db.SaveChangesAsync(ct);

        db.Orders.AddRange(CreateHistoricalOrders(users.Where(u => u.Role == UserRole.Customer).ToList(), products));
        await db.SaveChangesAsync(ct);

        logger.LogInformation("Seeded {Users} users, {Categories} categories, {Products} products.",
            users.Count, categories.Count, products.Count);
    }

    private List<User> CreateUsers() =>
    [
        new() { Email = AdminEmail, FullName = "Store Admin", Role = UserRole.Admin, PasswordHash = passwordHasher.Hash("Admin123!") },
        new() { Email = CustomerEmail, FullName = "Demo Customer", Role = UserRole.Customer, PasswordHash = passwordHasher.Hash("Customer123!") },
        new() { Email = "shopper.two@example.com", FullName = "Sample Shopper", Role = UserRole.Customer, PasswordHash = passwordHasher.Hash("Customer123!") }
    ];

    private static IEnumerable<Order> CreateHistoricalOrders(List<User> customers, List<Product> products)
    {
        // Deterministic pseudo-random data so the dashboard looks the same on every fresh database.
        var random = new Random(42);
        OrderStatus[] statuses =
        [
            OrderStatus.Delivered, OrderStatus.Delivered, OrderStatus.Shipped, OrderStatus.Paid,
            OrderStatus.Paid, OrderStatus.Pending, OrderStatus.Cancelled
        ];

        for (var i = 0; i < 18; i++)
        {
            var customer = customers[i % customers.Count];
            var status = statuses[random.Next(statuses.Length)];
            // Pending orders are recent: older ones would be cancelled at once by the unpaid-order expiry job.
            var createdAt = status == OrderStatus.Pending
                ? DateTime.UtcNow.AddHours(-random.Next(1, 6))
                : DateTime.UtcNow.Date.AddDays(-random.Next(1, 28)).AddHours(random.Next(8, 22));
            var order = new Order
            {
                OrderNumber = $"SS-{createdAt:yyyyMMdd}-{1000 + i}",
                UserId = customer.Id,
                Status = status,
                CreatedAt = createdAt,
                ShippingFullName = customer.FullName,
                ShippingAddressLine = $"{random.Next(1, 200)} Example Street",
                ShippingCity = "Sample City",
                ShippingPostalCode = $"{random.Next(10000, 99999)}",
                ShippingCountry = "Demo Country"
            };

            foreach (var product in products.OrderBy(_ => random.Next()).Take(random.Next(1, 4)))
            {
                order.Items.Add(new OrderItem
                {
                    ProductId = product.Id,
                    ProductName = product.Name,
                    UnitPrice = product.Price,
                    Quantity = random.Next(1, 4)
                });
            }

            order.TotalAmount = order.Items.Sum(item => item.UnitPrice * item.Quantity);
            yield return order;
        }
    }
}
