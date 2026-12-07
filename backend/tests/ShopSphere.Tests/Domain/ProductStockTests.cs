using ShopSphere.Core.Entities;

namespace ShopSphere.Tests.Domain;

public class ProductStockTests
{
    [Fact]
    public void DecreaseStock_ReducesStock()
    {
        var product = new Product { Name = "Mug", Stock = 10 };

        product.DecreaseStock(3);

        Assert.Equal(7, product.Stock);
    }

    [Fact]
    public void DecreaseStock_MoreThanAvailable_Throws_AndLeavesStockUntouched()
    {
        var product = new Product { Name = "Mug", Stock = 2 };

        Assert.Throws<InvalidOperationException>(() => product.DecreaseStock(3));
        Assert.Equal(2, product.Stock);
    }
}
