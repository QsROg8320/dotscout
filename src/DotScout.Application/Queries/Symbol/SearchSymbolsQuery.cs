using DotScout.Application.Common;
using DotScout.Domain.Enums;
using DotScout.Domain.Ports;
using DotScout.Domain.ValueObjects;
using FluentResults;
using LiteBus.Queries.Abstractions;

namespace DotScout.Application.Queries.Symbol;

public sealed record SearchSymbolsQuery(
    string Pattern,
    string? Kind,
    bool Regex = false,
    int Limit = 50,
    int Offset = 0,
    bool IncludePackages = false) : IQuery<Result<SearchSymbolsResult>>;

public sealed record SearchSymbolsResult(
    string Pattern,
    string? Kind,
    IReadOnlyList<SearchResultDto> Results,
    int Total,
    int Offset,
    int Limit,
    bool HasMore);

public sealed record SearchResultDto(
    string Name,
    string FullName,
    string Kind,
    string? Signature,
    string File,
    int Line);

public sealed class SearchSymbolsQueryHandler : IQueryHandler<SearchSymbolsQuery, Result<SearchSymbolsResult>>
{
    private readonly ISymbolRepository _symbols;
    private readonly IWorkspaceProvider _workspace;

    public SearchSymbolsQueryHandler(ISymbolRepository symbols, IWorkspaceProvider workspace)
    {
        _symbols = symbols;
        _workspace = workspace;
    }

    public async Task<Result<SearchSymbolsResult>> HandleAsync(SearchSymbolsQuery query, CancellationToken ct)
    {
        await _workspace.EnsureLoadedAsync(ct);

        SymbolKind? kind = null;
        if (!string.IsNullOrWhiteSpace(query.Kind))
        {
            if (!Enum.TryParse<SymbolKind>(query.Kind, true, out var k))
                return Result.Fail(new AppError("INVALID_KIND", $"Unknown symbol kind: {query.Kind}"));
            kind = k;
        }

        var pagination = new Pagination(query.Offset, Math.Clamp(query.Limit, 1, 500));
        var results = await _symbols.SearchAsync(query.Pattern, kind, query.Regex, pagination, query.IncludePackages, ct);

        var dtos = results.Select(s => new SearchResultDto(
            s.Name.Value,
            string.IsNullOrEmpty(s.ContainingType.Value) ? s.Name.Value : $"{s.ContainingType.Value}.{s.Name.Value}",
            s.Kind.ToString(),
            s.Signature,
            s.File.Value,
            s.Location.From.Value
        )).ToList();

        return Result.Ok(new SearchSymbolsResult(
            query.Pattern,
            query.Kind,
            dtos,
            dtos.Count,
            query.Offset,
            query.Limit,
            dtos.Count >= query.Limit));
    }
}
