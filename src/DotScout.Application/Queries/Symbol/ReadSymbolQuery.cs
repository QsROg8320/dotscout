using DotScout.Application.Common;
using DotScout.Domain.Ports;
using DotScout.Domain.ValueObjects;
using FluentResults;
using LiteBus.Queries.Abstractions;

namespace DotScout.Application.Queries.Symbol;

public sealed record ReadSymbolQuery(
    string File,
    string Symbol,
    int? Line = null) : IQuery<Result<ReadSymbolResult>>;

public sealed record ReadSymbolResult(
    string Name,
    string Kind,
    string Signature,
    int? StartLine,
    int? EndLine,
    string SourceText);

public sealed class ReadSymbolQueryHandler : IQueryHandler<ReadSymbolQuery, Result<ReadSymbolResult>>
{
    private readonly ISymbolRepository _symbols;
    private readonly IWorkspaceProvider _workspace;

    public ReadSymbolQueryHandler(ISymbolRepository symbols, IWorkspaceProvider workspace)
    {
        _symbols = symbols;
        _workspace = workspace;
    }

    public async Task<Result<ReadSymbolResult>> HandleAsync(ReadSymbolQuery query, CancellationToken ct)
    {
        await _workspace.EnsureLoadedAsync(ct);

        var source = await _symbols.ReadSourceAsync(new FilePath(query.File), new SymbolName(query.Symbol), query.Line, ct);

        if (source is null)
            return Result.Fail(new AppError("SYMBOL_NOT_FOUND", $"Symbol '{query.Symbol}' not found in {query.File}"));

        return Result.Ok(new ReadSymbolResult(
            query.Symbol,
            source.Kind,
            source.Signature,
            source.StartLine,
            source.EndLine,
            source.Source));
    }
}
