using DotScout.Application.Common;
using DotScout.Cli.Output;

namespace DotScout.E2E.Tests.Output;

public class ResponseEnvelopeTests
{
    [Test]
    public async Task Success_HasEmptyErrorsAndWarnings()
    {
        var env = ResponseEnvelopeFactory.Success("cmd", new { x = 1 }, 10);
        await Assert.That(env.Ok).IsTrue();
        await Assert.That(env.Errors).IsEmpty();
        await Assert.That(env.Warnings).IsEmpty();
    }

    [Test]
    public async Task Success_WithWarnings_IncludesWarnings()
    {
        var warnings = new List<WarningDto> { new("CODE", "msg") };
        var env = ResponseEnvelopeFactory.Success("cmd", null, 10, warnings);
        await Assert.That(env.Ok).IsTrue();
        await Assert.That(env.Warnings).Count().IsEqualTo(1);
        await Assert.That(env.Warnings[0].Code).IsEqualTo("CODE");
    }

    [Test]
    public async Task Failure_MapsAppErrorFields()
    {
        var appError = new AppError("MY_CODE", "my message",
            hint: "my hint",
            installCommand: "cmd install",
            learnMore: "https://example.com",
            details: new { key = "val" });

        var env = ResponseEnvelopeFactory.Failure("cmd",
            new[] { (FluentResults.IError)appError }, 10);

        await Assert.That(env.Ok).IsFalse();
        await Assert.That(env.Errors[0].Code).IsEqualTo("MY_CODE");
        await Assert.That(env.Errors[0].Message).IsEqualTo("my message");
        await Assert.That(env.Errors[0].Hint).IsEqualTo("my hint");
        await Assert.That(env.Errors[0].InstallCommand).IsEqualTo("cmd install");
        await Assert.That(env.Errors[0].LearnMore).IsEqualTo("https://example.com");
        await Assert.That(env.Errors[0].Details).IsNotNull();
    }

    [Test]
    public async Task Failure_PlainError_UsesGenericCode()
    {
        var error = new FluentResults.Error("something failed");
        var env = ResponseEnvelopeFactory.Failure("cmd", new[] { (FluentResults.IError)error }, 10);
        await Assert.That(env.Errors[0].Code).IsEqualTo("ERROR");
    }

    [Test]
    public async Task Exception_MapsToInternalError()
    {
        var env = ResponseEnvelopeFactory.Exception("cmd", new InvalidOperationException("boom"), 5);
        await Assert.That(env.Ok).IsFalse();
        await Assert.That(env.Errors[0].Code).IsEqualTo("INTERNAL_ERROR");
        await Assert.That(env.Errors[0].Message).Contains("boom");
    }
}
