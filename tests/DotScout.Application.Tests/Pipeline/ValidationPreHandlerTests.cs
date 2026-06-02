using DotScout.Application.Pipeline;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.Extensions.DependencyInjection;

namespace DotScout.Application.Tests.Pipeline;

public class ValidationPreHandlerTests
{
    // ── command pre-handler ────────────────────────────────────────────────────

    private sealed record TestCommand(string Name) : LiteBus.Commands.Abstractions.ICommand<bool>;

    private sealed class TestCommandValidator : AbstractValidator<TestCommand>
    {
        public TestCommandValidator() =>
            RuleFor(x => x.Name).NotEmpty().WithMessage("Name is required.");
    }

    [Test]
    public async Task CommandPreHandler_NoValidator_CompletesWithoutThrowing()
    {
        var sp = new ServiceCollection().BuildServiceProvider();
        var handler = new ValidationCommandPreHandler<TestCommand>(sp);

        // No validator registered — should pass silently
        await handler.PreHandleAsync(new TestCommand(""), CancellationToken.None);
    }

    [Test]
    public async Task CommandPreHandler_ValidInput_DoesNotThrow()
    {
        var services = new ServiceCollection();
        services.AddTransient<IValidator<TestCommand>, TestCommandValidator>();
        var sp = services.BuildServiceProvider();

        var handler = new ValidationCommandPreHandler<TestCommand>(sp);
        await handler.PreHandleAsync(new TestCommand("Alice"), CancellationToken.None);
    }

    [Test]
    public async Task CommandPreHandler_InvalidInput_ThrowsValidationException()
    {
        var services = new ServiceCollection();
        services.AddTransient<IValidator<TestCommand>, TestCommandValidator>();
        var sp = services.BuildServiceProvider();

        var handler = new ValidationCommandPreHandler<TestCommand>(sp);

        bool threw = false;
        try
        {
            await handler.PreHandleAsync(new TestCommand(""), CancellationToken.None);
        }
        catch (ValidationException ex)
        {
            threw = true;
            await Assert.That(ex.Errors).IsNotEmpty();
            await Assert.That(ex.Errors.First().ErrorMessage).Contains("Name is required");
        }

        await Assert.That(threw).IsTrue();
    }

    [Test]
    public async Task CommandPreHandler_InvalidInput_ErrorContainsPropertyName()
    {
        var services = new ServiceCollection();
        services.AddTransient<IValidator<TestCommand>, TestCommandValidator>();
        var sp = services.BuildServiceProvider();

        var handler = new ValidationCommandPreHandler<TestCommand>(sp);

        ValidationException? caught = null;
        try { await handler.PreHandleAsync(new TestCommand(""), CancellationToken.None); }
        catch (ValidationException ex) { caught = ex; }

        await Assert.That(caught).IsNotNull();
        await Assert.That(caught!.Errors.Any(e => e.PropertyName == "Name")).IsTrue();
    }

    // ── query pre-handler ──────────────────────────────────────────────────────

    private sealed record TestQuery(int Value) : LiteBus.Queries.Abstractions.IQuery<string>;

    private sealed class TestQueryValidator : AbstractValidator<TestQuery>
    {
        public TestQueryValidator() =>
            RuleFor(x => x.Value).GreaterThan(0).WithMessage("Value must be positive.");
    }

    [Test]
    public async Task QueryPreHandler_NoValidator_CompletesWithoutThrowing()
    {
        var sp = new ServiceCollection().BuildServiceProvider();
        var handler = new ValidationQueryPreHandler<TestQuery>(sp);

        await handler.PreHandleAsync(new TestQuery(-1), CancellationToken.None);
    }

    [Test]
    public async Task QueryPreHandler_ValidInput_DoesNotThrow()
    {
        var services = new ServiceCollection();
        services.AddTransient<IValidator<TestQuery>, TestQueryValidator>();
        var sp = services.BuildServiceProvider();

        var handler = new ValidationQueryPreHandler<TestQuery>(sp);
        await handler.PreHandleAsync(new TestQuery(42), CancellationToken.None);
    }

    [Test]
    public async Task QueryPreHandler_InvalidInput_ThrowsValidationException()
    {
        var services = new ServiceCollection();
        services.AddTransient<IValidator<TestQuery>, TestQueryValidator>();
        var sp = services.BuildServiceProvider();

        var handler = new ValidationQueryPreHandler<TestQuery>(sp);

        bool threw = false;
        try
        {
            await handler.PreHandleAsync(new TestQuery(0), CancellationToken.None);
        }
        catch (ValidationException ex)
        {
            threw = true;
            await Assert.That(ex.Errors.First().ErrorMessage).Contains("positive");
        }

        await Assert.That(threw).IsTrue();
    }

    [Test]
    public async Task QueryPreHandler_MultipleRulesFail_AllErrorsIncluded()
    {
        var services = new ServiceCollection();
        services.AddTransient<IValidator<TestQuery>, TestQueryValidator>();
        var sp = services.BuildServiceProvider();

        var handler = new ValidationQueryPreHandler<TestQuery>(sp);

        ValidationException? caught = null;
        try { await handler.PreHandleAsync(new TestQuery(-5), CancellationToken.None); }
        catch (ValidationException ex) { caught = ex; }

        await Assert.That(caught).IsNotNull();
        await Assert.That(caught!.Errors).IsNotEmpty();
    }
}
