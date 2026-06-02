using DotScout.Application.Common;
using DotScout.Domain.Entities;
using DotScout.Domain.Ports;
using DotScout.Domain.ValueObjects;
using FluentResults;
using LiteBus.Queries.Abstractions;

namespace DotScout.Application.Queries.Symbol;

public sealed record ResolveTypeQuery(
    string File,
    int Line,
    string Variable) : IQuery<Result<ResolveTypeResult>>;

public sealed record ResolveTypeResult(
    string Variable,
    string File,
    int Line,
    ResolvedType Type);

public sealed class ResolveTypeQueryHandler : IQueryHandler<ResolveTypeQuery, Result<ResolveTypeResult>>
{
    private readonly ISymbolRepository _symbols;
    private readonly IWorkspaceProvider _workspace;

    public ResolveTypeQueryHandler(ISymbolRepository symbols, IWorkspaceProvider workspace)
    {
        _symbols = symbols;
        _workspace = workspace;
    }

    public async Task<Result<ResolveTypeResult>> HandleAsync(ResolveTypeQuery query, CancellationToken ct)
    {
        await _workspace.EnsureLoadedAsync(ct);

        var resolved = await _symbols.ResolveTypeAsync(new FilePath(query.File), query.Line, new SymbolName(query.Variable), ct);

        if (resolved is null)
            return Result.Fail(new AppError("SYMBOL_NOT_FOUND", $"Could not resolve type for '{query.Variable}' at line {query.Line} in {query.File}"));

        return Result.Ok(new ResolveTypeResult(query.Variable, query.File, query.Line, resolved));
    }
}
