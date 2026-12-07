using System.Net;
using ShopSphere.IntegrationTests.Infrastructure;

namespace ShopSphere.IntegrationTests;

public class AuthorizationTests(ShopSphereApiFactory factory) : IntegrationTest(factory)
{
    [Theory]
    [InlineData("/cart")]
    [InlineData("/orders")]
    [InlineData("/notifications")]
    [InlineData("/admin/orders")]
    public async Task ProtectedEndpoints_RejectAnonymousCallers(string path)
    {
        var response = await Anonymous().GetAsync(V1 + path);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData("/admin/orders")]
    [InlineData("/admin/reports/sales")]
    public async Task AdminEndpoints_ForbidCustomers(string path)
    {
        var customer = await ClientForAsync(TestData.AliceEmail);
        var response = await customer.GetAsync(V1 + path);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Theory]
    [InlineData("/admin/orders")]
    [InlineData("/admin/reports/sales")]
    public async Task AdminEndpoints_AllowAdmins(string path)
    {
        var admin = await ClientForAsync(TestData.AdminEmail);
        var response = await admin.GetAsync(V1 + path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Customers_CannotSeeOtherCustomersOrders()
    {
        var alice = await ClientForAsync(TestData.AliceEmail);
        await AddToCartAsync(alice, Data.MouseId, 1);
        var order = await (await CheckoutAsync(alice)).ReadAsync<Core.DTOs.OrderDto>();

        var bob = await ClientForAsync(TestData.BobEmail);
        var response = await bob.GetAsync($"{V1}/orders/{order.Id}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode); // 404, not 403: ids cannot be probed
    }
}
