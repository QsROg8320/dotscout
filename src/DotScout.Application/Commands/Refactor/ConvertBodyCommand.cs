using DotScout.Application.Common;
using DotScout.Domain.Entities;
using DotScout.Domain.Ports;
using DotScout.Domain.ValueObjects;
using FluentResults;
using LiteBus.Commands.Abstractions;

namespace DotScout.Application.Commands.Refactor;

public sealed record ConvertBodyCommand(
    string File,
    int Line,
    string Symbol) : ICommand<Result<EditResult>>;

public sealed class ConvertBodyCommandHandler
    : ICommandHandler<ConvertBodyCommand, Result<EditResult>>
{
    private readonly ISymbolRepository _symbols;
    private readonly IWorkspaceProvider _workspace;

    public ConvertBodyCommandHandler(ISymbolRepository symbols, IWorkspaceProvider workspace)
    {
        _symbols = symbols;
        _workspace = workspace;
    }

    public async Task<Result<EditResult>> HandleAsync(ConvertBodyCommand command, CancellationToken ct)
    {
        await _workspace.EnsureLoadedAsync(ct);

        var result = await _symbols.ConvertBodyAsync(
            new FilePath(command.File), command.Line, new SymbolName(command.Symbol), ct);

        if (!result.EditApplied)
            return Result.Fail(new AppError("CONVERT_FAILED",
                result.CompileErrors.FirstOrDefault()?.Message ?? "Cannot convert body"));

        return Result.Ok(result);
    }
}
