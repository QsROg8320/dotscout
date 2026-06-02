using DotScout.Application.Common;
using DotScout.Domain.Entities;
using DotScout.Domain.Ports;
using DotScout.Domain.ValueObjects;
using FluentResults;
using FluentValidation;
using LiteBus.Commands.Abstractions;

namespace DotScout.Application.Commands.Style;

public sealed record FixStyleCommand(
    string File,
    bool DryRun = false) : ICommand<Result<StyleFixResult>>;

public sealed class FixStyleCommandValidator : AbstractValidator<FixStyleCommand>
{
    public FixStyleCommandValidator() => RuleFor(x => x.File).NotEmpty();
}

public sealed class FixStyleCommandHandler : ICommandHandler<FixStyleCommand, Result<StyleFixResult>>
{
    private readonly IStyleAnalyzer _analyzer;
    private readonly IWorkspaceProvider _workspace;

    public FixStyleCommandHandler(IStyleAnalyzer analyzer, IWorkspaceProvider workspace)
    {
        _analyzer = analyzer;
        _workspace = workspace;
    }

    public async Task<Result<StyleFixResult>> HandleAsync(FixStyleCommand command, CancellationToken ct)
    {
        var filePath = PathHelper.Resolve(command.File);

        await _workspace.EnsureLoadedAsync(ct);

        if (!System.IO.File.Exists(filePath))
            return Result.Fail(new AppError("FILE_NOT_FOUND", $"File not found: {filePath}"));

        var result = await _analyzer.FixAsync(new FilePath(filePath), command.DryRun, ct);
        return Result.Ok(result);
    }
}
