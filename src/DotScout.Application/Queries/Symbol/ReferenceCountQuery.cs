using DotScout.Application.Common;
using DotScout.Domain.Ports;
using DotScout.Domain.ValueObjects;
using FluentResults;
using LiteBus.Queries.Abstractions;

namespace DotScout.Application.Queries.Symbol;

public sealed record ReferenceCountQuery(
    string File,
    int Line,
    string Symbol) : IQuery<Result<ReferenceCountResult>>;

public sealed record ReferenceCountResult(string Symbol, int Count);

public sealed class ReferenceCountQueryHandler
    : IQueryHandler<ReferenceCountQuery, Result<ReferenceCountResult>>
{
    private readonly ISymbolRepository _symbols;
    private readonly IWorkspaceProvider _workspace;

    public ReferenceCountQueryHandler(ISymbolRepository symbols, IWorkspaceProvider workspace)
    {
        _symbols = symbols;
        _workspace = workspace;
    }

    public async Task<Result<ReferenceCountResult>> HandleAsync(ReferenceCountQuery query, CancellationToken ct)
    {
        await _workspace.EnsureLoadedAsync(ct);

        var count = await _symbols.CountReferencesAsync(
            new FilePath(query.File), query.Line, new SymbolName(query.Symbol), ct);

        return Result.Ok(new ReferenceCountResult(query.Symbol, count));
    }
}
