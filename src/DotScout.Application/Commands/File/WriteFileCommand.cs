using DotScout.Application.Common;
using DotScout.Domain.Ports;
using DotScout.Domain.ValueObjects;
using FluentResults;
using FluentValidation;
using LiteBus.Commands.Abstractions;

namespace DotScout.Application.Commands.File;

public sealed record WriteFileCommand(string FilePath, string Content) : ICommand<Result<WriteFileResult>>;
public sealed record WriteFileResult(string File, int BytesWritten);

public sealed class WriteFileCommandValidator : AbstractValidator<WriteFileCommand>
{
    public WriteFileCommandValidator()
    {
        RuleFor(x => x.FilePath).NotEmpty();
        RuleFor(x => x.Content).NotNull();
    }
}

public sealed class WriteFileCommandHandler : ICommandHandler<WriteFileCommand, Result<WriteFileResult>>
{
    private readonly IFileRepository _files;
    public WriteFileCommandHandler(IFileRepository files) => _files = files;

    public async Task<Result<WriteFileResult>> HandleAsync(WriteFileCommand command, CancellationToken ct)
    {
        await _files.WriteFileAsync(new DotScout.Domain.ValueObjects.FilePath(command.FilePath), command.Content, ct);
        return Result.Ok(new WriteFileResult(command.FilePath, command.Content.Length));
    }
}
