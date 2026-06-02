using DotScout.Application.Common;
using FluentResults;

namespace DotScout.Cli.Output;

public sealed record ResponseEnvelope(
    bool Ok,
    string Command,
    object? Data,
    IReadOnlyList<ErrorDto> Errors,
    IReadOnlyList<WarningDto> Warnings,
    long DurationMs);

public sealed record ErrorDto(
    string Code,
    string Message,
    string? Hint = null,
    string? InstallCommand = null,
    string? LearnMore = null,
    object? Details = null);

public sealed record WarningDto(
    string Code,
    string Message,
    string? Hint = null,
    string? InstallCommand = null,
    string? LearnMore = null);

public static class ResponseEnvelopeFactory
{
    public static ResponseEnvelope Success(
        string command, object? data, long durationMs,
        IReadOnlyList<WarningDto>? warnings = null) =>
        new(true, command, data, [], warnings ?? [], durationMs);

    public static ResponseEnvelope Failure(
        string command, IEnumerable<IError> errors, long durationMs,
        IReadOnlyList<WarningDto>? warnings = null) =>
        new(false, command, null,
            errors.Select(e =>
            {
                var ae = e as AppError;
                return new ErrorDto(
                    ae?.Code ?? "ERROR",
                    e.Message,
                    ae?.Hint,
                    ae?.InstallCommand,
                    ae?.LearnMore,
                    ae?.Details);
            }).ToList(),
            warnings ?? [],
            durationMs);

    public static ResponseEnvelope Exception(string command, Exception ex, long durationMs) =>
        new(false, command, null,
            [ExceptionMapper.Map(ex)],
            [],
            durationMs);
}
