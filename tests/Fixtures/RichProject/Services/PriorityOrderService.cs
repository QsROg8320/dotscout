using RichProject.Models;

namespace RichProject.Services;

/// <summary>Order service variant that gives priority processing to large orders.</summary>
public class PriorityOrderService : OrderService
{
    private const decimal PriorityThreshold = 1000m;

    public PriorityOrderService(IOrderRepository repository, ILogger logger)
        : base(repository, logger) { }

    public override async Task<OrderResult> ProcessAsync(Order order, CancellationToken ct = default)
    {
        if (order.Total >= PriorityThreshold)
            return await ProcessPriorityAsync(order, ct);
        return await base.ProcessAsync(order, ct);
    }

    private async Task<OrderResult> ProcessPriorityAsync(Order order, CancellationToken ct)
    {
        // Priority processing logic
        return await base.ProcessAsync(order, ct);
    }
}
