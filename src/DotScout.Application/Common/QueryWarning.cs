namespace DotScout.Application.Common;

/// <summary>
/// A structured warning produced by an application query handler.
/// Converted to <c>WarningDto</c> at the CLI layer.
/// </summary>
public sealed record QueryWarning(
    string Code,
    string Message,
    string? Hint = null,
    string? InstallCommand = null,
    string? LearnMore = null);
