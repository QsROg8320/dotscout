using FluentResults;

namespace DotScout.Application.Common;

public sealed class AppError : Error
{
    public string Code { get; }
    public string? Hint { get; }
    public string? InstallCommand { get; }
    public string? LearnMore { get; }
    public object? Details { get; }

    public AppError(
        string code,
        string message,
        string? hint = null,
        string? installCommand = null,
        string? learnMore = null,
        object? details = null) : base(message)
    {
        Code = code;
        Hint = hint;
        InstallCommand = installCommand;
        LearnMore = learnMore;
        Details = details;
    }
}
