using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using ShopSphere.Core.DTOs;
using ShopSphere.Core.Entities;
using ShopSphere.IntegrationTests.Infrastructure;

namespace ShopSphere.IntegrationTests;

public class AuthTests(ShopSphereApiFactory factory) : IntegrationTest(factory)
{
    [Fact]
    public async Task Register_ThenAccessProtectedEndpoint_WithIssuedAccessToken()
    {
        var register = await Anonymous().PostAsJsonAsync($"{V1}/auth/register",
            new RegisterRequest("New.User@Test.local", "Passw0rd!", "New User"));
        Assert.Equal(HttpStatusCode.Created, register.StatusCode);
        var auth = await register.ReadAsync<AuthResponse>();

        var client = Anonymous();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        var me = await (await client.GetAsync($"{V1}/auth/me")).ReadAsync<UserDto>();

        Assert.Equal("new.user@test.local", me.Email);
        Assert.Equal("Customer", me.Role);
    }

    [Fact]
    public async Task Login_WithWrongPassword_Returns401ProblemDetails_WithTraceId()
    {
        var response = await Anonymous().PostAsJsonAsync($"{V1}/auth/login", new LoginRequest(TestData.AliceEmail, "nope-nope"));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.ReadAsync<Dictionary<string, object>>();
        Assert.True(problem.ContainsKey("traceId"));
    }

    [Fact]
    public async Task Refresh_RotatesTheToken_AndTheOldOneStopsWorking()
    {
        var login = await LoginAsync(TestData.AliceEmail);

        var refreshed = await Anonymous().PostAsJsonAsync($"{V1}/auth/refresh", new RefreshTokenRequest(login.RefreshToken));
        Assert.Equal(HttpStatusCode.OK, refreshed.StatusCode);
        var rotated = await refreshed.ReadAsync<AuthResponse>();
        Assert.NotEqual(login.RefreshToken, rotated.RefreshToken);

        var stored = await WithDbAsync(db => db.RefreshTokens.AsNoTracking().OrderBy(t => t.Id).ToListAsync());
        Assert.Equal(2, stored.Count);
        Assert.Equal(RefreshTokenRevocation.Rotated, stored[0].RevokedReason);
        Assert.Equal(stored[0].FamilyId, stored[1].FamilyId);
        Assert.Null(stored[1].RevokedAt);
        Assert.DoesNotContain(stored, t => t.TokenHash == login.RefreshToken || t.TokenHash == rotated.RefreshToken);
    }

    [Fact]
    public async Task ReusingARotatedRefreshToken_RevokesTheWholeFamily()
    {
        var login = await LoginAsync(TestData.AliceEmail);
        var rotated = await (await Anonymous().PostAsJsonAsync($"{V1}/auth/refresh",
            new RefreshTokenRequest(login.RefreshToken))).ReadAsync<AuthResponse>();

        // An attacker replays the stolen, already-rotated token...
        var replay = await Anonymous().PostAsJsonAsync($"{V1}/auth/refresh", new RefreshTokenRequest(login.RefreshToken));
        Assert.Equal(HttpStatusCode.Unauthorized, replay.StatusCode);

        // ...which also kills the legitimate user's current token.
        var legit = await Anonymous().PostAsJsonAsync($"{V1}/auth/refresh", new RefreshTokenRequest(rotated.RefreshToken));
        Assert.Equal(HttpStatusCode.Unauthorized, legit.StatusCode);

        var reasons = await WithDbAsync(db => db.RefreshTokens.Select(t => t.RevokedReason).ToListAsync());
        Assert.Contains(RefreshTokenRevocation.ReuseDetected, reasons);
        Assert.DoesNotContain(null, reasons);
    }

    [Fact]
    public async Task ConcurrentRefreshWithTheSameToken_OnlyOneSucceeds()
    {
        var login = await LoginAsync(TestData.AliceEmail);

        var responses = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ =>
            Anonymous().PostAsJsonAsync($"{V1}/auth/refresh", new RefreshTokenRequest(login.RefreshToken))));

        Assert.True(responses.Count(r => r.StatusCode == HttpStatusCode.OK) <= 1);
        Assert.Contains(responses, r => r.StatusCode == HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Logout_RevokesTheRefreshToken()
    {
        var login = await LoginAsync(TestData.BobEmail);

        var logout = await Anonymous().PostAsJsonAsync($"{V1}/auth/logout", new RefreshTokenRequest(login.RefreshToken));
        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);

        var refresh = await Anonymous().PostAsJsonAsync($"{V1}/auth/refresh", new RefreshTokenRequest(login.RefreshToken));
        Assert.Equal(HttpStatusCode.Unauthorized, refresh.StatusCode);
    }
}
