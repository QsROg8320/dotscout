using RichProject.Models;

namespace RichProject.Services;

/// <summary>Contract for order management operations.</summary>
public interface IOrderService
{
    /// <summary>Process an order and return the result.</summary>
    Task<OrderResult> ProcessAsync(Order order, CancellationToken ct = default);

    /// <summary>Get an order by ID.</summary>
    Task<Order?> GetByIdAsync(Guid id, CancellationToken ct = default);

    /// <summary>Cancel an existing order.</summary>
    Task<bool> CancelAsync(Guid id, CancellationToken ct = default);
}

/// <summary>Result of processing an order.</summary>
public record OrderResult(Guid OrderId, bool Success, string? ErrorMessage = null);
