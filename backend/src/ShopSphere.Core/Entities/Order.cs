using ShopSphere.Core.Enums;

namespace ShopSphere.Core.Entities;

public class Order : BaseEntity
{
    public string OrderNumber { get; set; } = string.Empty;
    public int UserId { get; set; }
    public User? User { get; set; }
    public OrderStatus Status { get; set; } = OrderStatus.Pending;
    public decimal TotalAmount { get; set; }
    public DateTime? UpdatedAt { get; set; }

    public string ShippingFullName { get; set; } = string.Empty;
    public string ShippingAddressLine { get; set; } = string.Empty;
    public string ShippingCity { get; set; } = string.Empty;
    public string ShippingPostalCode { get; set; } = string.Empty;
    public string ShippingCountry { get; set; } = string.Empty;

    public ICollection<OrderItem> Items { get; set; } = new List<OrderItem>();
}

public class OrderItem
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public Order? Order { get; set; }
    public int ProductId { get; set; }
    public Product? Product { get; set; }

    /// <summary>Snapshot of the product name at purchase time.</summary>
    public string ProductName { get; set; } = string.Empty;

    /// <summary>Snapshot of the unit price at purchase time.</summary>
    public decimal UnitPrice { get; set; }
    public int Quantity { get; set; }

    /// <summary>Persisted computed column (UnitPrice * Quantity) in SQL Server.</summary>
    public decimal LineTotal { get; private set; }
}
