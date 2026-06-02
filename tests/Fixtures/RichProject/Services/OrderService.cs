using RichProject.Models;

namespace RichProject.Services;

/// <summary>Default implementation of order management.</summary>
public class OrderService : IOrderService
{
    private readonly IOrderRepository _repository;
    private readonly ILogger _logger;
    private readonly Dictionary<Guid, Order> _cache = new();

    public OrderService(IOrderRepository repository, ILogger logger)
    {
        _repository = repository;
        _logger = logger;
    }

    /// <summary>Process and persist an order.</summary>
    public virtual async Task<OrderResult> ProcessAsync(Order order, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(order);

        if (order.Items.Count == 0)
            return new OrderResult(order.Id, false, "Order has no items");

        var total = CalculateTotal(order);
        if (total <= 0)
            return new OrderResult(order.Id, false, "Order total must be positive");

        await _repository.SaveAsync(order, ct);
        _cache[order.Id] = order;
        _logger.Log($"Processed order {order.Id} total={total}");

        return new OrderResult(order.Id, true);
    }

    /// <summary>Get order by ID, checking cache first.</summary>
    public async Task<Order?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        if (_cache.TryGetValue(id, out var cached))
            return cached;
        return await _repository.GetAsync(id, ct);
    }

    /// <summary>Cancel an order if it is still pending.</summary>
    public async Task<bool> CancelAsync(Guid id, CancellationToken ct = default)
    {
        var order = await GetByIdAsync(id, ct);
        if (order == null) return false;
        if (order.Status != OrderStatus.Pending) return false;

        var cancelled = order with { Status = OrderStatus.Cancelled };
        await _repository.SaveAsync(cancelled, ct);
        _cache[id] = cancelled;
        return true;
    }

    private decimal CalculateTotal(Order order)
    {
        decimal total = 0;
        foreach (var item in order.Items)
        {
            if (item.Price <= 0) continue;
            total += item.Price * item.Quantity;
        }
        return total;
    }
}
