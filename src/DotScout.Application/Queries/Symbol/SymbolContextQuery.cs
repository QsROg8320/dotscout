using DotScout.Application.Common;
using DotScout.Domain.Entities;
using DotScout.Domain.Ports;
using DotScout.Domain.ValueObjects;
using FluentResults;
using LiteBus.Queries.Abstractions;

namespace DotScout.Application.Queries.Symbol;

public sealed record SymbolContextQuery(
    string File,
    int Line,
    string Symbol) : IQuery<Result<SymbolContext>>;

public sealed class SymbolContextQueryHandler : IQueryHandler<SymbolContextQuery, Result<SymbolContext>>
{
    private readonly ISymbolRepository _symbols;
    private readonly IWorkspaceProvider _workspace;

    public SymbolContextQueryHandler(ISymbolRepository symbols, IWorkspaceProvider workspace)
    {
        _symbols = symbols;
        _workspace = workspace;
    }

    public async Task<Result<SymbolContext>> HandleAsync(SymbolContextQuery query, CancellationToken ct)
    {
        await _workspace.EnsureLoadedAsync(ct);

        var ctx = await _symbols.GetContextAsync(
            new FilePath(query.File), query.Line, new SymbolName(query.Symbol), ct);

        if (ctx is null)
            return Result.Fail(new AppError("SYMBOL_NOT_FOUND",
                $"Symbol '{query.Symbol}' not found at line {query.Line} in {query.File}"));

        return Result.Ok(ctx);
    }
}
