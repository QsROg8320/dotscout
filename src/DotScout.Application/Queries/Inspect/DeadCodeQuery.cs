using DotScout.Application.Common;
using DotScout.Domain.Ports;
using DotScout.Domain.ValueObjects;
using FluentResults;
using LiteBus.Queries.Abstractions;

namespace DotScout.Application.Queries.Inspect;

public sealed record DeadCodeQuery(
    bool IncludePublic = false,
    int Limit = 50,
    int Offset = 0) : IQuery<Result<DeadCodeResult>>;

public sealed record DeadCodeResult(
    IReadOnlyList<DeadSymbolDto> DeadSymbols,
    int ScannedSymbols,
    int Total,
    int Offset,
    int Limit,
    bool HasMore);

public sealed record DeadSymbolDto(
    string Name,
    string FullName,
    string Kind,
    string Accessibility,
    string File,
    int Line,
    string? Context);

public sealed class DeadCodeQueryHandler : IQueryHandler<DeadCodeQuery, Result<DeadCodeResult>>
{
    private readonly ISymbolRepository _symbols;
    private readonly IWorkspaceProvider _workspace;

    public DeadCodeQueryHandler(ISymbolRepository symbols, IWorkspaceProvider workspace)
    {
        _symbols = symbols;
        _workspace = workspace;
    }

    public async Task<Result<DeadCodeResult>> HandleAsync(DeadCodeQuery query, CancellationToken ct)
    {
        await _workspace.EnsureLoadedAsync(ct);

        var pagination = new Pagination(query.Offset, Math.Clamp(query.Limit, 1, 500));
        var deadSymbols = await _symbols.FindDeadCodeAsync(query.IncludePublic, pagination, ct);

        var dtos = deadSymbols.Select(s => new DeadSymbolDto(
            s.Name.Value,
            string.IsNullOrEmpty(s.ContainingType.Value) ? s.Name.Value : $"{s.ContainingType.Value}.{s.Name.Value}",
            s.Kind.ToString(),
            s.Scope.ToString(),
            s.File.Value,
            s.Location.From.Value,
            null
        )).ToList();

        return Result.Ok(new DeadCodeResult(
            dtos,
            dtos.Count,
            dtos.Count,
            query.Offset,
            query.Limit,
            dtos.Count >= query.Limit));
    }
}
