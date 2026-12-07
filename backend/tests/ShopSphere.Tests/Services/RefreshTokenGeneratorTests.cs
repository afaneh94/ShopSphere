using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using ShopSphere.Core.DTOs;
using ShopSphere.Data;
using ShopSphere.Services.Auth;
using ShopSphere.Tests.Infrastructure;

namespace ShopSphere.Tests.Services;

public class RefreshTokenGeneratorTests
{
    [Fact]
    public void Create_ReturnsUrlSafeToken_AndItsSha256Hash()
    {
        var (token, hash) = RefreshTokenGenerator.Create();

        Assert.Equal(43, token.Length); // 32 random bytes, base64url without padding
        Assert.DoesNotContain('+', token);
        Assert.DoesNotContain('/', token);
        Assert.Equal(64, hash.Length);
        Assert.Equal(hash, RefreshTokenGenerator.Hash(token));
    }

    [Fact]
    public void Create_NeverRepeats()
    {
        var tokens = Enumerable.Range(0, 1_000).Select(_ => RefreshTokenGenerator.Create().Token).ToHashSet();
        Assert.Equal(1_000, tokens.Count);
    }

    [Fact]
    public async Task Login_PersistsOnlyTheHashOfTheRefreshToken()
    {
        var db = new TestDatabase();
        var jwt = Options.Create(new JwtSettings { SigningKey = "unit-test-signing-key-at-least-32-bytes-long!" });
        var service = new AuthService(new UnitOfWork(db.CreateContext()), new PasswordHasher(),
            new TokenService(jwt, TimeProvider.System), jwt, TimeProvider.System,
            NullLogger<AuthService>.Instance);

        var response = await service.RegisterAsync(new RegisterRequest("hash@example.com", "Passw0rd!", "Hash"));

        await using var verify = db.CreateContext();
        var stored = Assert.Single(verify.RefreshTokens);
        Assert.NotEqual(response.RefreshToken, stored.TokenHash);
        Assert.Equal(RefreshTokenGenerator.Hash(response.RefreshToken), stored.TokenHash);
        Assert.Null(stored.RevokedAt);
    }
}
