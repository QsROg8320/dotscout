using DotScout.Application.Common;
using DotScout.Domain.Ports;
using DotScout.Domain.ValueObjects;
using FluentResults;
using LiteBus.Queries.Abstractions;

namespace DotScout.Application.Queries.Inspect;

public sealed record OverridesQuery(
    string File,
    int Line,
    string Symbol,
    int Limit = 50,
    int Offset = 0) : IQuery<Result<OverridesResult>>;

public sealed record OverridesResult(
    string Symbol,
    string? Signature,
    string? DeclaredIn,
    IReadOnlyList<OverrideDto> Overrides,
    int Total,
    int Offset,
    int Limit,
    bool HasMore);

public sealed record OverrideDto(
    string Name,
    string FullName,
    string Kind,
    string File,
    int Line);

public sealed class OverridesQueryHandler : IQueryHandler<OverridesQuery, Result<OverridesResult>>
{
    private readonly ISymbolRepository _symbols;
    private readonly IWorkspaceProvider _workspace;

    public OverridesQueryHandler(ISymbolRepository symbols, IWorkspaceProvider workspace)
    {
        _symbols = symbols;
        _workspace = workspace;
    }

    public async Task<Result<OverridesResult>> HandleAsync(OverridesQuery query, CancellationToken ct)
    {
        await _workspace.EnsureLoadedAsync(ct);

        var pagination = new Pagination(query.Offset, Math.Clamp(query.Limit, 1, 500));
        var overrides = await _symbols.FindOverridesAsync(new FilePath(query.File), query.Line, new SymbolName(query.Symbol), pagination, ct);

        var dtos = overrides.Select(o => new OverrideDto(
            o.Name.Value,
            string.IsNullOrEmpty(o.ContainingType.Value) ? o.Name.Value : $"{o.ContainingType.Value}.{o.Name.Value}",
            o.Kind.ToString(),
            o.File.Value,
            o.Location.From.Value
        )).ToList();

        return Result.Ok(new OverridesResult(
            query.Symbol,
            null,
            query.File,
            dtos,
            dtos.Count,
            query.Offset,
            query.Limit,
            dtos.Count >= query.Limit));
    }
}
