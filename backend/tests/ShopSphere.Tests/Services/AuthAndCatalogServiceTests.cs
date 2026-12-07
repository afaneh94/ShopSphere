using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using ShopSphere.Core.DTOs;
using ShopSphere.Core.Exceptions;
using ShopSphere.Data;
using ShopSphere.Services.Auth;
using ShopSphere.Services.Catalog;
using ShopSphere.Tests.Infrastructure;

namespace ShopSphere.Tests.Services;

public class AuthAndCatalogServiceTests
{
    private readonly TestDatabase _db = new();

    private AuthService CreateAuthService()
    {
        var jwt = Options.Create(new JwtSettings { SigningKey = "unit-test-signing-key-at-least-32-bytes-long!" });
        return new AuthService(
            new UnitOfWork(_db.CreateContext()), new PasswordHasher(), new TokenService(jwt, TimeProvider.System),
            jwt, TimeProvider.System, NullLogger<AuthService>.Instance);
    }

    [Fact]
    public async Task Register_ThenLogin_ReturnsTokenForCustomerRole()
    {
        await CreateAuthService().RegisterAsync(new RegisterRequest("New.User@Example.com", "Passw0rd!", "New User"));

        var login = await CreateAuthService().LoginAsync(new LoginRequest("new.user@example.com", "Passw0rd!"));

        Assert.False(string.IsNullOrWhiteSpace(login.AccessToken));
        Assert.False(string.IsNullOrWhiteSpace(login.RefreshToken));
        Assert.Equal("Customer", login.User.Role);
        Assert.Equal("new.user@example.com", login.User.Email);
    }

    [Fact]
    public async Task Register_DuplicateEmail_Conflicts()
    {
        await CreateAuthService().RegisterAsync(new RegisterRequest("dup@example.com", "Passw0rd!", "Dup"));

        await Assert.ThrowsAsync<ConflictException>(() =>
            CreateAuthService().RegisterAsync(new RegisterRequest("DUP@example.com", "Passw0rd!", "Dup")));
    }

    [Fact]
    public async Task Login_WrongPassword_IsUnauthorized()
    {
        await CreateAuthService().RegisterAsync(new RegisterRequest("user@example.com", "Passw0rd!", "User"));

        await Assert.ThrowsAsync<UnauthorizedException>(() =>
            CreateAuthService().LoginAsync(new LoginRequest("user@example.com", "wrong-password")));
    }

    [Fact]
    public async Task ProductSearch_FiltersByPriceRange_AndPages()
    {
        _db.Seed(); // Phone 500, Cable 9.99, Retired (inactive) 1
        var service = new ProductService(new UnitOfWork(_db.CreateContext()), TestCache.Create());

        var result = await service.SearchAsync(new ProductQueryParameters { MinPrice = 5, MaxPrice = 600, PageSize = 1, SortBy = ProductSortBy.Price });

        Assert.Equal(2, result.TotalCount);
        Assert.Equal(2, result.TotalPages);
        Assert.Equal("Cable", Assert.Single(result.Items).Name);
    }

    [Fact]
    public async Task ProductSearch_InvalidPriceRange_IsRejected()
    {
        var service = new ProductService(new UnitOfWork(_db.CreateContext()), TestCache.Create());

        await Assert.ThrowsAsync<BusinessRuleException>(() =>
            service.SearchAsync(new ProductQueryParameters { MinPrice = 100, MaxPrice = 10 }));
    }
}
