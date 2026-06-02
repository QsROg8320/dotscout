using DotScout.Application.Common;
using DotScout.Domain.Entities;
using DotScout.Domain.Ports;
using DotScout.Domain.ValueObjects;
using FluentResults;
using LiteBus.Queries.Abstractions;

namespace DotScout.Application.Queries.Symbol;

public sealed record GotoImplementationQuery(
    string File,
    int Line,
    string Symbol) : IQuery<Result<GotoImplementationResult>>;

public sealed record GotoImplementationResult(
    string Symbol,
    IReadOnlyList<ImplementationDto> Implementations);

public sealed record ImplementationDto(
    string FullName,
    string Kind,
    string Signature,
    string File,
    int Line,
    string? Context);

public sealed class GotoImplementationQueryHandler
    : IQueryHandler<GotoImplementationQuery, Result<GotoImplementationResult>>
{
    private readonly ISymbolRepository _symbols;
    private readonly IWorkspaceProvider _workspace;

    public GotoImplementationQueryHandler(ISymbolRepository symbols, IWorkspaceProvider workspace)
    {
        _symbols = symbols;
        _workspace = workspace;
    }

    public async Task<Result<GotoImplementationResult>> HandleAsync(
        GotoImplementationQuery query, CancellationToken ct)
    {
        await _workspace.EnsureLoadedAsync(ct);

        var impls = await _symbols.FindImplementationsAsync(
            new FilePath(query.File), query.Line, new SymbolName(query.Symbol), ct);

        var dtos = impls.Select(i => new ImplementationDto(
            i.FullName,
            i.Kind.ToString(),
            i.DecompiledSignature ?? i.FullName,
            i.File ?? "",
            i.Line ?? 0,
            i.Context)).ToList();

        return Result.Ok(new GotoImplementationResult(query.Symbol, dtos));
    }
}
