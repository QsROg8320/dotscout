using FluentValidation;
using LiteBus.Commands.Abstractions;
using LiteBus.Queries.Abstractions;
using Microsoft.Extensions.DependencyInjection;

namespace DotScout.Application.Pipeline;

/// <summary>
/// Open-generic pre-handler that runs FluentValidation before every command handler.
/// Throws <see cref="ValidationException"/> when validation fails — the CLI layer
/// catches it and formats it as a structured error response.
/// </summary>
public sealed class ValidationCommandPreHandler<T> : ICommandPreHandler<T>
    where T : ICommand
{
    private readonly IServiceProvider _sp;

    public ValidationCommandPreHandler(IServiceProvider sp) => _sp = sp;

    public async Task PreHandleAsync(T message, CancellationToken ct)
    {
        var validator = _sp.GetService<IValidator<T>>();
        if (validator is null) return;

        var ctx    = new ValidationContext<T>(message);
        var result = await validator.ValidateAsync(ctx, ct);
        if (!result.IsValid)
            throw new ValidationException(result.Errors);
    }
}

/// <summary>
/// Open-generic pre-handler that runs FluentValidation before every query handler.
/// </summary>
public sealed class ValidationQueryPreHandler<T> : IQueryPreHandler<T>
    where T : IQuery
{
    private readonly IServiceProvider _sp;

    public ValidationQueryPreHandler(IServiceProvider sp) => _sp = sp;

    public async Task PreHandleAsync(T message, CancellationToken ct)
    {
        var validator = _sp.GetService<IValidator<T>>();
        if (validator is null) return;

        var ctx    = new ValidationContext<T>(message);
        var result = await validator.ValidateAsync(ctx, ct);
        if (!result.IsValid)
            throw new ValidationException(result.Errors);
    }
}
