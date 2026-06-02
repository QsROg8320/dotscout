using DotScout.Application.Common;
using DotScout.Domain.Entities;
using DotScout.Domain.Ports;
using DotScout.Domain.ValueObjects;
using FluentResults;
using LiteBus.Queries.Abstractions;

namespace DotScout.Application.Queries.Inspect;

public sealed record MetricsQuery(
    string File,
    string? Symbol = null,
    int Limit = 100,
    int Offset = 0) : IQuery<Result<MetricsResult>>;

public sealed record MetricsResult(
    string File,
    string? Symbol,
    TypeMetrics? SingleMetrics,
    IReadOnlyList<TypeMetrics>? AllMetrics,
    int Total,
    int Offset,
    int Limit,
    bool HasMore);

public sealed class MetricsQueryHandler : IQueryHandler<MetricsQuery, Result<MetricsResult>>
{
    private readonly IMetricsCalculator _metrics;
    private readonly IWorkspaceProvider _workspace;

    public MetricsQueryHandler(IMetricsCalculator metrics, IWorkspaceProvider workspace)
    {
        _metrics = metrics;
        _workspace = workspace;
    }

    public async Task<Result<MetricsResult>> HandleAsync(MetricsQuery query, CancellationToken ct)
    {
        await _workspace.EnsureLoadedAsync(ct);

        if (!string.IsNullOrWhiteSpace(query.Symbol))
        {
            var single = await _metrics.CalculateSymbolAsync(new FilePath(query.File), new SymbolName(query.Symbol), ct);

            if (single is null)
                return Result.Fail(new AppError("SYMBOL_NOT_FOUND", $"Symbol '{query.Symbol}' not found in {query.File}"));

            return Result.Ok(new MetricsResult(query.File, query.Symbol, single, null, 1, 0, 1, false));
        }
        else
        {
            var pagination = new Pagination(query.Offset, Math.Clamp(query.Limit, 1, 500));
            var all = await _metrics.CalculateFileAsync(new FilePath(query.File), pagination, ct);

            return Result.Ok(new MetricsResult(
                query.File,
                null,
                null,
                all,
                all.Count,
                query.Offset,
                query.Limit,
                all.Count >= query.Limit));
        }
    }
}
