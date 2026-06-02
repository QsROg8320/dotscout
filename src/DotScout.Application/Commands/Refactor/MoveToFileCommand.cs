using DotScout.Application.Common;
using DotScout.Domain.Entities;
using DotScout.Domain.Ports;
using DotScout.Domain.ValueObjects;
using FluentResults;
using LiteBus.Commands.Abstractions;

namespace DotScout.Application.Commands.Refactor;

public sealed record MoveToFileCommand(
    string File,
    string Symbol,
    int? Line = null,
    string? NewFilePath = null,
    bool DryRun = false) : ICommand<Result<MoveToFileResult>>;

public sealed class MoveToFileCommandHandler
    : ICommandHandler<MoveToFileCommand, Result<MoveToFileResult>>
{
    private readonly ISymbolRepository _symbols;
    private readonly IWorkspaceProvider _workspace;

    public MoveToFileCommandHandler(ISymbolRepository symbols, IWorkspaceProvider workspace)
    {
        _symbols = symbols;
        _workspace = workspace;
    }

    public async Task<Result<MoveToFileResult>> HandleAsync(MoveToFileCommand command, CancellationToken ct)
    {
        await _workspace.EnsureLoadedAsync(ct);

        var destPath = command.NewFilePath
            ?? Path.Combine(Path.GetDirectoryName(command.File) ?? ".", $"{command.Symbol}.cs");

        var result = await _symbols.MoveToFileAsync(
            new FilePath(command.File),
            new SymbolName(command.Symbol),
            command.Line,
            destPath,
            command.DryRun,
            ct);

        if (!result.Applied && !command.DryRun)
            return Result.Fail(new AppError("SYMBOL_NOT_FOUND",
                $"Type '{command.Symbol}' not found in {command.File}"));

        return Result.Ok(result);
    }
}
