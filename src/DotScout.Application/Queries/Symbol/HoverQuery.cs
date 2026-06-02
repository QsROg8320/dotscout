using DotScout.Application.Common;
using DotScout.Domain.Entities;
using DotScout.Domain.Ports;
using DotScout.Domain.ValueObjects;
using FluentResults;
using LiteBus.Queries.Abstractions;

namespace DotScout.Application.Queries.Symbol;

public sealed record HoverQuery(
    string File,
    int Line,
    string Symbol) : IQuery<Result<SymbolHover>>;

public sealed class HoverQueryHandler : IQueryHandler<HoverQuery, Result<SymbolHover>>
{
    private readonly ISymbolRepository _symbols;
    private readonly IWorkspaceProvider _workspace;

    public HoverQueryHandler(ISymbolRepository symbols, IWorkspaceProvider workspace)
    {
        _symbols = symbols;
        _workspace = workspace;
    }

    public async Task<Result<SymbolHover>> HandleAsync(HoverQuery query, CancellationToken ct)
    {
        await _workspace.EnsureLoadedAsync(ct);

        var hover = await _symbols.HoverAsync(new FilePath(query.File), query.Line, new SymbolName(query.Symbol), ct);

        if (hover is null)
            return Result.Fail(new AppError("SYMBOL_NOT_FOUND", $"No hover info found for '{query.Symbol}' at line {query.Line} in {query.File}"));

        return Result.Ok(hover);
    }
}
