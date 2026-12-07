using System.Net;
using ShopSphere.IntegrationTests.Infrastructure;

namespace ShopSphere.IntegrationTests;

/// <summary>Cross-cutting behaviour: health probes, correlation ids, security headers, problem details.</summary>
public class PlatformTests(ShopSphereApiFactory factory) : IntegrationTest(factory)
{
    [Theory]
    [InlineData("/health/live")]
    [InlineData("/health/ready")]
    public async Task HealthEndpoints_AreHealthy(string path)
    {
        var response = await Anonymous().GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("\"Healthy\"", await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ReadinessReportsTheDatabaseCheck_LivenessDoesNot()
    {
        Assert.Contains("database", await Anonymous().GetStringAsync("/health/ready"), StringComparison.Ordinal);
        Assert.DoesNotContain("database", await Anonymous().GetStringAsync("/health/live"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task CorrelationId_IsEchoed_AndGeneratedWhenMissing()
    {
        var client = Anonymous();
        using var request = new HttpRequestMessage(HttpMethod.Get, $"{V1}/categories");
        request.Headers.Add("X-Correlation-ID", "test-123");
        var echoed = await client.SendAsync(request);
        Assert.Equal("test-123", echoed.Headers.GetValues("X-Correlation-ID").Single());

        var generated = await client.GetAsync($"{V1}/categories");
        Assert.Matches("^[0-9a-f]{32}$", generated.Headers.GetValues("X-Correlation-ID").Single());
    }

    [Fact]
    public async Task UnsafeCorrelationIds_AreReplaced()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"{V1}/categories");
        request.Headers.TryAddWithoutValidation("X-Correlation-ID", "<script>alert(1)</script>");
        var response = await Anonymous().SendAsync(request);
        Assert.NotEqual("<script>alert(1)</script>", response.Headers.GetValues("X-Correlation-ID").Single());
    }

    [Fact]
    public async Task ProblemDetails_CarryTraceAndCorrelationIds()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"{V1}/products/999999");
        request.Headers.Add("X-Correlation-ID", "corr-404");
        var response = await Anonymous().SendAsync(request);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var problem = await response.ReadAsync<Dictionary<string, object>>();
        Assert.Equal("corr-404", problem["correlationId"].ToString());
        Assert.StartsWith("00-", problem["traceId"].ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task SecurityHeaders_ArePresent()
    {
        var response = await Anonymous().GetAsync($"{V1}/categories");

        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("DENY", response.Headers.GetValues("X-Frame-Options").Single());
        Assert.Equal("no-referrer", response.Headers.GetValues("Referrer-Policy").Single());
        Assert.Contains("default-src 'none'", response.Headers.GetValues("Content-Security-Policy").Single(), StringComparison.Ordinal);
    }
}
