using DotScout.Application.Common;
using DotScout.Domain.Entities;
using DotScout.Domain.Ports;
using FluentResults;
using FluentValidation;
using LiteBus.Queries.Abstractions;

namespace DotScout.Application.Queries.Decompile;

public sealed record DecompileTypeQuery(
    string TypeName,
    string? Assembly = null) : IQuery<Result<SymbolDefinition>>;

public sealed class DecompileTypeQueryValidator : AbstractValidator<DecompileTypeQuery>
{
    public DecompileTypeQueryValidator() => RuleFor(x => x.TypeName).NotEmpty();
}

public sealed class DecompileTypeQueryHandler : IQueryHandler<DecompileTypeQuery, Result<SymbolDefinition>>
{
    private readonly IDecompilerService _decompiler;
    private readonly IWorkspaceProvider _workspace;

    public DecompileTypeQueryHandler(IDecompilerService decompiler, IWorkspaceProvider workspace)
    {
        _decompiler = decompiler;
        _workspace = workspace;
    }

    public async Task<Result<SymbolDefinition>> HandleAsync(DecompileTypeQuery query, CancellationToken ct)
    {
        await _workspace.EnsureLoadedAsync(ct);
        var result = await _decompiler.FindTypeAsync(query.TypeName, query.Assembly, ct);
        if (result is null)
            return Result.Fail(DiagnosticsHelper.ILSpyNotFound());
        return Result.Ok(result);
    }
}
