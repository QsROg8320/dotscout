using DotScout.Application.Common;
using DotScout.Domain.Ports;
using DotScout.Domain.ValueObjects;
using FluentResults;
using FluentValidation;
using LiteBus.Commands.Abstractions;

namespace DotScout.Application.Commands.File;

public sealed record CreateFileCommand(
    string FilePath,
    string Kind,        // class | interface | enum | record | struct
    string Name,
    string? Namespace = null) : ICommand<Result<CreateFileResult>>;

public sealed record CreateFileResult(string File, string GeneratedContent);

public sealed class CreateFileCommandValidator : AbstractValidator<CreateFileCommand>
{
    private static readonly string[] ValidKinds = ["class", "interface", "enum", "record", "struct"];
    public CreateFileCommandValidator()
    {
        RuleFor(x => x.FilePath).NotEmpty();
        RuleFor(x => x.Name).NotEmpty();
        RuleFor(x => x.Kind).Must(k => ValidKinds.Contains(k.ToLower()))
            .WithMessage("Kind must be one of: class, interface, enum, record, struct");
    }
}

public sealed class CreateFileCommandHandler : ICommandHandler<CreateFileCommand, Result<CreateFileResult>>
{
    private readonly IFileRepository _files;
    public CreateFileCommandHandler(IFileRepository files) => _files = files;

    public async Task<Result<CreateFileResult>> HandleAsync(CreateFileCommand command, CancellationToken ct)
    {
        var content = GenerateContent(command);
        await _files.CreateFileAsync(
            new DotScout.Domain.ValueObjects.FilePath(command.FilePath), content, ct);
        return Result.Ok(new CreateFileResult(command.FilePath, content));
    }

    private static string GenerateContent(CreateFileCommand cmd)
    {
        var ns = cmd.Namespace ?? "MyApp";
        var kind = cmd.Kind.ToLower();
        return kind switch
        {
            "enum" => $"namespace {ns};\n\npublic enum {cmd.Name}\n{{\n}}\n",
            "interface" => $"namespace {ns};\n\npublic interface {cmd.Name}\n{{\n}}\n",
            "record" => $"namespace {ns};\n\npublic sealed record {cmd.Name}();\n",
            "struct" => $"namespace {ns};\n\npublic readonly struct {cmd.Name}\n{{\n}}\n",
            _ => $"namespace {ns};\n\npublic class {cmd.Name}\n{{\n}}\n"
        };
    }
}
