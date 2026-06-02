using DotScout.Application.Common;
using DotScout.Domain.Entities;
using DotScout.Domain.Ports;
using DotScout.Domain.ValueObjects;
using FluentResults;
using LiteBus.Queries.Abstractions;

namespace DotScout.Application.Queries.Symbol;

public sealed record GotoDefinitionQuery(
    string File,
    int Line,
    string Symbol) : IQuery<Result<GotoDefinitionResult>>;

public sealed record GotoDefinitionResult(
    string Symbol,
    string Kind,
    DefinitionLocationDto? DefinedIn,
    bool IsExternal,
    string? Assembly,
    DecompiledInfoDto? Decompiled);

public sealed record DefinitionLocationDto(string File, int? Line, string? Context);
public sealed record DecompiledInfoDto(string? Signature, string? XmlDoc);

public sealed class GotoDefinitionQueryHandler : IQueryHandler<GotoDefinitionQuery, Result<GotoDefinitionResult>>
{
    private readonly ISymbolRepository _symbols;
    private readonly IWorkspaceProvider _workspace;

    public GotoDefinitionQueryHandler(ISymbolRepository symbols, IWorkspaceProvider workspace)
    {
        _symbols = symbols;
        _workspace = workspace;
    }

    public async Task<Result<GotoDefinitionResult>> HandleAsync(GotoDefinitionQuery query, CancellationToken ct)
    {
        await _workspace.EnsureLoadedAsync(ct);

        var def = await _symbols.GotoDefinitionAsync(new FilePath(query.File), query.Line, new SymbolName(query.Symbol), ct);

        if (def is null)
            return Result.Fail(new AppError("SYMBOL_NOT_FOUND", $"Definition of '{query.Symbol}' not found"));

        DefinitionLocationDto? definedIn = (def.File != null || def.Line != null)
            ? new DefinitionLocationDto(def.File ?? string.Empty, def.Line, def.Context)
            : null;

        DecompiledInfoDto? decompiled = (def.DecompiledSignature != null || def.XmlDoc != null)
            ? new DecompiledInfoDto(def.DecompiledSignature, def.XmlDoc)
            : null;

        return Result.Ok(new GotoDefinitionResult(
            def.FullName,
            def.Kind.ToString(),
            definedIn,
            def.IsExternal,
            def.Assembly,
            decompiled));
    }
}
