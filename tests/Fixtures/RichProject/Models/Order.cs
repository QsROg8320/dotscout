namespace RichProject.Models;

/// <summary>Represents a customer order.</summary>
public record Order(Guid Id, string CustomerName, IReadOnlyList<OrderItem> Items, OrderStatus Status)
{
    public decimal Total => Items.Sum(i => i.Price * i.Quantity);
}

/// <summary>An item in an order.</summary>
public record OrderItem(string ProductName, decimal Price, int Quantity);
