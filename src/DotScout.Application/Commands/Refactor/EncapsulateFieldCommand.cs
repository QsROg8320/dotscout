using DotScout.Application.Common;
using DotScout.Domain.Entities;
using DotScout.Domain.Ports;
using DotScout.Domain.ValueObjects;
using FluentResults;
using LiteBus.Commands.Abstractions;

namespace DotScout.Application.Commands.Refactor;

public sealed record EncapsulateFieldCommand(
    string File,
    int Line,
    string Symbol) : ICommand<Result<EditResult>>;

public sealed class EncapsulateFieldCommandHandler
    : ICommandHandler<EncapsulateFieldCommand, Result<EditResult>>
{
    private readonly ISymbolRepository _symbols;
    private readonly IWorkspaceProvider _workspace;

    public EncapsulateFieldCommandHandler(ISymbolRepository symbols, IWorkspaceProvider workspace)
    {
        _symbols = symbols;
        _workspace = workspace;
    }

    public async Task<Result<EditResult>> HandleAsync(EncapsulateFieldCommand command, CancellationToken ct)
    {
        await _workspace.EnsureLoadedAsync(ct);

        var result = await _symbols.EncapsulateFieldAsync(
            new FilePath(command.File), command.Line, new SymbolName(command.Symbol), ct);

        if (!result.EditApplied)
            return Result.Fail(new AppError("ENCAPSULATE_FAILED",
                result.CompileErrors.FirstOrDefault()?.Message ?? "Cannot encapsulate field"));

        return Result.Ok(result);
    }
}
