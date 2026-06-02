using DotScout.Application.Common;
using DotScout.Domain.Ports;
using DotScout.Domain.ValueObjects;
using FluentResults;
using FluentValidation;
using LiteBus.Commands.Abstractions;

namespace DotScout.Application.Commands.File;

public sealed record FormatFileCommand(string FilePath) : ICommand<Result<FormatFileResult>>;
public sealed record FormatFileResult(string File, int ChangesApplied, string? Description = null);

public sealed class FormatFileCommandValidator : AbstractValidator<FormatFileCommand>
{
    public FormatFileCommandValidator() => RuleFor(x => x.FilePath).NotEmpty();
}

public sealed class FormatFileCommandHandler : ICommandHandler<FormatFileCommand, Result<FormatFileResult>>
{
    private readonly IFormattingService _formatter;
    private readonly IWorkspaceProvider _workspace;

    public FormatFileCommandHandler(IFormattingService formatter, IWorkspaceProvider workspace)
    {
        _formatter = formatter;
        _workspace = workspace;
    }

    public async Task<Result<FormatFileResult>> HandleAsync(FormatFileCommand command, CancellationToken ct)
    {
        var filePath = PathHelper.Resolve(command.FilePath);

        if (!System.IO.File.Exists(filePath))
            return Result.Fail(new AppError("FILE_NOT_FOUND", $"File not found: {filePath}"));

        await _workspace.EnsureLoadedAsync(ct);

        try
        {
            var (newText, changes) = await _formatter.FormatFileAsync(new FilePath(filePath), ct);

            if (changes > 0)
            {
                var tmp = filePath + ".dotscout.tmp";
                await System.IO.File.WriteAllTextAsync(tmp, newText, ct);
                System.IO.File.Move(tmp, filePath, overwrite: true);
            }

            var description = changes > 0
                ? $"Applied {changes} formatting change{(changes == 1 ? "" : "s")}"
                : "File is already properly formatted";
            return Result.Ok(new FormatFileResult(filePath, changes, description));
        }
        catch (FileNotFoundException ex)
        {
            return Result.Fail(new AppError("FILE_NOT_IN_PROJECT", ex.Message,
                "Run 'check compile' to ensure the project is loaded."));
        }
    }
}
