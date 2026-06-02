using DotScout.Domain.Entities;
using DotScout.Domain.ValueObjects;

namespace DotScout.Domain.Ports;

public interface IMetricsCalculator
{
    Task<IReadOnlyList<TypeMetrics>> CalculateFileAsync(FilePath file, Pagination pagination, CancellationToken ct = default);
    Task<TypeMetrics?> CalculateSymbolAsync(FilePath file, SymbolName symbol, CancellationToken ct = default);
}
