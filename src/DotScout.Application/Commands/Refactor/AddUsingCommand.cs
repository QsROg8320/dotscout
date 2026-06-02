using DotScout.Application.Common;
using DotScout.Domain.Ports;
using DotScout.Domain.ValueObjects;
using FluentResults;
using FluentValidation;
using LiteBus.Commands.Abstractions;

namespace DotScout.Application.Commands.Refactor;

public sealed record AddUsingCommand(string File, string Namespace) : ICommand<Result<UsingResult>>;
public sealed record RemoveUsingCommand(string File, string Namespace) : ICommand<Result<UsingResult>>;
public sealed record UsingResult(string File, string Namespace, bool AlreadyPresent, int? InsertedAtLine, bool Added = false, bool Removed = false);

public sealed class AddUsingCommandValidator : AbstractValidator<AddUsingCommand>
{
    public AddUsingCommandValidator()
    {
        RuleFor(x => x.File).NotEmpty();
        RuleFor(x => x.Namespace).NotEmpty();
    }
}

public sealed class RemoveUsingCommandValidator : AbstractValidator<RemoveUsingCommand>
{
    public RemoveUsingCommandValidator()
    {
        RuleFor(x => x.File).NotEmpty();
        RuleFor(x => x.Namespace).NotEmpty();
    }
}

public sealed class AddUsingCommandHandler : ICommandHandler<AddUsingCommand, Result<UsingResult>>
{
    private readonly IFileRepository _files;
    public AddUsingCommandHandler(IFileRepository files) => _files = files;

    public async Task<Result<UsingResult>> HandleAsync(AddUsingCommand command, CancellationToken ct)
    {
        var filePath = PathHelper.Resolve(command.File);

        if (!System.IO.File.Exists(filePath))
            return Result.Fail(new AppError("FILE_NOT_FOUND", $"File not found: {filePath}"));

        var lines = (await System.IO.File.ReadAllLinesAsync(filePath, ct)).ToList();
        var usingLine = $"using {command.Namespace};";

        if (lines.Any(l => l.Trim() == usingLine))
            return Result.Ok(new UsingResult(filePath, command.Namespace, true, null, Added: false));

        // Find insertion point: after last existing using or at top
        int insertAt = 0;
        for (int i = 0; i < lines.Count; i++)
        {
            if (lines[i].TrimStart().StartsWith("using ")) insertAt = i + 1;
            else if (insertAt > 0) break;
        }

        lines.Insert(insertAt, usingLine);
        await System.IO.File.WriteAllLinesAsync(filePath, lines, ct);
        return Result.Ok(new UsingResult(filePath, command.Namespace, false, insertAt + 1, Added: true));
    }
}

public sealed class RemoveUsingCommandHandler : ICommandHandler<RemoveUsingCommand, Result<UsingResult>>
{
    private readonly IFileRepository _files;
    public RemoveUsingCommandHandler(IFileRepository files) => _files = files;

    public async Task<Result<UsingResult>> HandleAsync(RemoveUsingCommand command, CancellationToken ct)
    {
        var filePath = PathHelper.Resolve(command.File);

        if (!System.IO.File.Exists(filePath))
            return Result.Fail(new AppError("FILE_NOT_FOUND", $"File not found: {filePath}"));

        var lines = (await System.IO.File.ReadAllLinesAsync(filePath, ct)).ToList();
        var usingLine = $"using {command.Namespace};";
        int removedCount = lines.RemoveAll(l => l.Trim() == usingLine);

        if (removedCount > 0)
            await System.IO.File.WriteAllLinesAsync(filePath, lines, ct);

        return Result.Ok(new UsingResult(filePath, command.Namespace,
            AlreadyPresent: removedCount == 0,
            InsertedAtLine: null,
            Removed: removedCount > 0));
    }
}
