using DotScout.Application.Common;
using DotScout.Domain.Enums;
using DotScout.Domain.Ports;
using DotScout.Domain.ValueObjects;
using FluentResults;
using LiteBus.Queries.Abstractions;

namespace DotScout.Application.Queries.Symbol;

public sealed record FindUsagesQuery(
    string File,
    int Line,
    string Symbol,
    int Limit = 50,
    int Offset = 0) : IQuery<Result<FindUsagesResult>>;

public sealed record FindUsagesResult(
    string Symbol,
    string Scope,
    UsageLocationDto DeclaredAt,
    IReadOnlyList<UsageLocationDto> Usages,
    int Total,
    int Offset,
    int Limit,
    bool HasMore);

public sealed record UsageLocationDto(string File, int Line, string Context);

public sealed class FindUsagesQueryHandler : IQueryHandler<FindUsagesQuery, Result<FindUsagesResult>>
{
    private readonly ISymbolRepository _symbols;
    private readonly IWorkspaceProvider _workspace;

    public FindUsagesQueryHandler(ISymbolRepository symbols, IWorkspaceProvider workspace)
    {
        _symbols = symbols;
        _workspace = workspace;
    }

    public async Task<Result<FindUsagesResult>> HandleAsync(FindUsagesQuery query, CancellationToken ct)
    {
        await _workspace.EnsureLoadedAsync(ct);

        var pagination = new Pagination(query.Offset, Math.Clamp(query.Limit, 1, 500));
        var usages = await _symbols.FindUsagesAsync(new FilePath(query.File), query.Line, new SymbolName(query.Symbol), pagination, ct);

        // Determine scope based on symbol kind
        string scope = "project";
        var hover = await _symbols.HoverAsync(new FilePath(query.File), query.Line, new SymbolName(query.Symbol), ct);
        if (hover != null && (hover.Kind == SymbolKind.LocalVariable || hover.Kind == SymbolKind.Parameter))
            scope = "method";

        var usageDtos = usages.Select(u => new UsageLocationDto(
            u.File.Value,
            u.Line.Value,
            u.Context
        )).ToList();

        return Result.Ok(new FindUsagesResult(
            query.Symbol,
            scope,
            new UsageLocationDto(query.File, query.Line, string.Empty),
            usageDtos,
            usageDtos.Count,
            query.Offset,
            query.Limit,
            usageDtos.Count >= query.Limit));
    }
}
