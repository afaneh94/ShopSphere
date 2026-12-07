using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using ShopSphere.Core.DTOs;
using ShopSphere.Data;

namespace ShopSphere.IntegrationTests.Infrastructure;

/// <summary>Base class: fresh baseline data before every test, plus small helpers for authenticated calls.</summary>
[Collection(ApiTestGroup.Name)]
public abstract class IntegrationTest(ShopSphereApiFactory factory) : IAsyncLifetime
{
    protected const string V1 = "/api/v1";

    protected ShopSphereApiFactory Factory { get; } = factory;
    protected TestData Data { get; private set; } = null!;

    public async Task InitializeAsync() => Data = await Factory.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    protected HttpClient Anonymous() => Factory.CreateClient();

    protected async Task<AuthResponse> LoginAsync(string email, string password = TestData.Password)
    {
        var response = await Anonymous().PostAsJsonAsync($"{V1}/auth/login", new LoginRequest(email, password));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<AuthResponse>(Json.Options))!;
    }

    protected async Task<HttpClient> ClientForAsync(string email)
    {
        var auth = await LoginAsync(email);
        var client = Factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        return client;
    }

    protected static readonly CheckoutRequest Address = new("Alice Example", "1 Test Street", "Testville", "12345", "Testland");

    protected static async Task<HttpResponseMessage> CheckoutAsync(HttpClient client, string? key = null, CheckoutRequest? body = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{V1}/orders/checkout")
        {
            Content = JsonContent.Create(body ?? Address)
        };
        request.Headers.Add("Idempotency-Key", key ?? Guid.NewGuid().ToString());
        return await client.SendAsync(request);
    }

    protected static async Task AddToCartAsync(HttpClient client, int productId, int quantity)
    {
        var response = await client.PostAsJsonAsync($"{V1}/cart/items", new AddCartItemRequest(productId, quantity));
        response.EnsureSuccessStatusCode();
    }

    /// <summary>Direct database access for arranging state and asserting on it.</summary>
    protected async Task<T> WithDbAsync<T>(Func<ShopSphereDbContext, Task<T>> action)
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        return await action(scope.ServiceProvider.GetRequiredService<ShopSphereDbContext>());
    }

    protected async Task WithDbAsync(Func<ShopSphereDbContext, Task> action)
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        await action(scope.ServiceProvider.GetRequiredService<ShopSphereDbContext>());
    }
}

public static class Json
{
    public static readonly System.Text.Json.JsonSerializerOptions Options = CreateOptions();

    private static System.Text.Json.JsonSerializerOptions CreateOptions()
    {
        var options = new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web);
        options.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter());
        return options;
    }

    public static async Task<T> ReadAsync<T>(this HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<T>(Options))!;
}
