using DotScout.Application.Common;
using DotScout.Domain.Entities;
using DotScout.Domain.Enums;
using DotScout.Domain.Ports;
using DotScout.Domain.ValueObjects;
using FluentResults;
using FluentValidation;
using LiteBus.Commands.Abstractions;

namespace DotScout.Application.Commands.Refactor;

public sealed record ExtractMethodCommand(
    string File,
    int From,
    int To,
    string MethodName,
    bool DryRun = false) : ICommand<Result<ExtractMethodResult>>;

public sealed class ExtractMethodCommandValidator : AbstractValidator<ExtractMethodCommand>
{
    public ExtractMethodCommandValidator()
    {
        RuleFor(x => x.File).NotEmpty();
        RuleFor(x => x.From).GreaterThan(0);
        RuleFor(x => x.To).GreaterThanOrEqualTo(x => x.From)
            .WithMessage("To must be >= From");
        RuleFor(x => x.MethodName).NotEmpty()
            .Matches(@"^[a-zA-Z_][a-zA-Z0-9_]*$")
            .WithMessage("MethodName must be a valid C# identifier");
    }
}

public sealed class ExtractMethodCommandHandler
    : ICommandHandler<ExtractMethodCommand, Result<ExtractMethodResult>>
{
    private readonly ISymbolRepository _symbols;
    private readonly IWorkspaceProvider _workspace;
    private readonly ICompileChecker _checker;

    public ExtractMethodCommandHandler(
        ISymbolRepository symbols,
        IWorkspaceProvider workspace,
        ICompileChecker checker)
    {
        _symbols = symbols;
        _workspace = workspace;
        _checker = checker;
    }

    public async Task<Result<ExtractMethodResult>> HandleAsync(
        ExtractMethodCommand command, CancellationToken ct)
    {
        var filePath = PathHelper.Resolve(command.File);

        if (!System.IO.File.Exists(filePath))
            return Result.Fail(new AppError("FILE_NOT_FOUND", $"File not found: {filePath}"));

        await _workspace.EnsureLoadedAsync(ct);

        try
        {
            var result = await _symbols.ExtractMethodAsync(
                new FilePath(filePath),
                command.From,
                command.To,
                command.MethodName,
                command.DryRun,
                ct);

            if (!result.EditApplied || command.DryRun)
                return Result.Ok(result);

            var content = await System.IO.File.ReadAllTextAsync(filePath, ct);
            var diagnostics = await _checker.CheckFileAsync(new FilePath(filePath), content, ct);
            var errors = diagnostics
                .Where(d => d.Severity == DiagnosticSeverity.Error)
                .ToList();

            return Result.Ok(result with { CompileErrors = errors });
        }
        catch (InvalidOperationException ex)
        {
            return Result.Fail(new AppError("EXTRACT_FAILED", ex.Message));
        }
    }
}
