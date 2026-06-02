using DotScout.Application.Common;
using DotScout.Domain.Entities;
using DotScout.Domain.Ports;
using DotScout.Domain.ValueObjects;
using FluentResults;
using FluentValidation;
using LiteBus.Commands.Abstractions;

namespace DotScout.Application.Commands.Symbol;

public sealed record EditSymbolCommand(
    string File,
    string Symbol,
    int? Line,
    string Content,
    bool DryRun = false,
    bool KeepTrivia = true) : ICommand<Result<EditResult>>;

public sealed class EditSymbolCommandValidator : AbstractValidator<EditSymbolCommand>
{
    public EditSymbolCommandValidator()
    {
        RuleFor(x => x.File).NotEmpty();
        RuleFor(x => x.Symbol).NotEmpty();
        RuleFor(x => x.Content).NotEmpty().MinimumLength(5);
    }
}

public sealed class EditSymbolCommandHandler
    : ICommandHandler<EditSymbolCommand, Result<EditResult>>
{
    private readonly ISymbolRepository _symbols;
    private readonly IWorkspaceProvider _workspace;
    private readonly ICompileChecker _checker;

    public EditSymbolCommandHandler(
        ISymbolRepository symbols,
        IWorkspaceProvider workspace,
        ICompileChecker checker)
    {
        _symbols = symbols;
        _workspace = workspace;
        _checker = checker;
    }

    public async Task<Result<EditResult>> HandleAsync(
        EditSymbolCommand command, CancellationToken ct)
    {
        var filePath = PathHelper.Resolve(command.File);

        await _workspace.EnsureLoadedAsync(ct);

        var editResult = await _symbols.EditSymbolAsync(
            new FilePath(filePath),
            new SymbolName(command.Symbol),
            command.Line,
            command.Content,
            command.DryRun,
            command.KeepTrivia,
            ct);

        // Surface AMBIGUOUS_SYMBOL as a top-level failure with structured candidates
        if (!editResult.EditApplied && editResult.Candidates?.Count > 0)
        {
            return Result.Fail(new AppError(
                "AMBIGUOUS_SYMBOL",
                $"Found {editResult.Candidates.Count} symbols. Add --line to disambiguate.",
                hint: "Add --line to disambiguate",
                details: editResult.Candidates));
        }

        // Surface SYMBOL_NOT_FOUND when the symbol doesn't exist in the file
        if (!editResult.EditApplied && editResult.CompileErrors.Any(e => e.Code == "EDIT_ERROR"))
        {
            var msg = editResult.CompileErrors.First(e => e.Code == "EDIT_ERROR").Message;
            return Result.Fail(new AppError("SYMBOL_NOT_FOUND", msg));
        }

        // If dry-run or edit failed, return as-is
        if (command.DryRun || !editResult.EditApplied)
            return Result.Ok(editResult);

        // After successful write, run compile check
        var content = await System.IO.File.ReadAllTextAsync(filePath, ct);
        var compileErrors = await _checker.CheckFileAsync(
            new FilePath(filePath), content, ct);

        var errors = compileErrors.Where(d =>
            d.Severity == DotScout.Domain.Enums.DiagnosticSeverity.Error).ToList();
        var warnings = compileErrors.Where(d =>
            d.Severity == DotScout.Domain.Enums.DiagnosticSeverity.Warning).ToList();

        return Result.Ok(editResult with
        {
            CompileErrors = errors,
            CompileWarnings = warnings
        });
    }
}
