using DotScout.Cli.Output;

namespace DotScout.E2E.Tests.Output;

public class PlainOutputFormatterTests
{
    // Use explicit TextWriter instances — avoids Console capture and parallel-test conflicts.

    [Test]
    public async Task Write_Success_PrintsDataToStdout()
    {
        var formatter = new PlainOutputFormatter();
        var envelope  = ResponseEnvelopeFactory.Success("test", new { value = 42 }, 10);

        var stdout = new StringWriter();
        var stderr = new StringWriter();
        formatter.Write(envelope, stdout, stderr);

        await Assert.That(stdout.ToString()).Contains("42");
        await Assert.That(stderr.ToString()).IsEmpty();
    }

    [Test]
    public async Task Write_Success_NullData_PrintsNothing()
    {
        var formatter = new PlainOutputFormatter();
        var envelope  = ResponseEnvelopeFactory.Success("test", null, 10);

        var stdout = new StringWriter();
        var stderr = new StringWriter();
        formatter.Write(envelope, stdout, stderr);

        await Assert.That(stdout.ToString().Trim()).IsEmpty();
        await Assert.That(stderr.ToString()).IsEmpty();
    }

    [Test]
    public async Task Write_Failure_PrintsErrorToStderr()
    {
        var formatter = new PlainOutputFormatter();
        var envelope  = new ResponseEnvelope(false, "cmd", null,
            [new ErrorDto("ERR_CODE", "Something went wrong", "Try this hint")],
            [], 5);

        var stdout = new StringWriter();
        var stderr = new StringWriter();
        formatter.Write(envelope, stdout, stderr);

        await Assert.That(stdout.ToString().Trim()).IsEmpty();
        await Assert.That(stderr.ToString()).Contains("ERR_CODE");
        await Assert.That(stderr.ToString()).Contains("Something went wrong");
        await Assert.That(stderr.ToString()).Contains("Try this hint");
    }

    [Test]
    public async Task Write_Failure_NoHint_DoesNotPrintHintLine()
    {
        var formatter = new PlainOutputFormatter();
        var envelope  = new ResponseEnvelope(false, "cmd", null,
            [new ErrorDto("CODE", "msg")], [], 5);

        var stderr = new StringWriter();
        formatter.Write(envelope, new StringWriter(), stderr);

        await Assert.That(stderr.ToString()).DoesNotContain("Hint:");
    }

    [Test]
    public async Task Write_Failure_MultipleErrors_PrintsAll()
    {
        var formatter = new PlainOutputFormatter();
        var envelope  = new ResponseEnvelope(false, "cmd", null,
            [
                new ErrorDto("E1", "first error"),
                new ErrorDto("E2", "second error"),
            ], [], 5);

        var stderr = new StringWriter();
        formatter.Write(envelope, new StringWriter(), stderr);

        await Assert.That(stderr.ToString()).Contains("first error");
        await Assert.That(stderr.ToString()).Contains("second error");
    }

    // ── JsonOutputFormatter delegation ────────────────────────────────────────

    [Test]
    public async Task JsonOutputFormatter_PlainMode_DelegatesToPlainFormatter()
    {
        var fmt      = new JsonOutputFormatter(plain: true);
        var envelope = ResponseEnvelopeFactory.Success("cmd", new { x = 1 }, 10);

        var stdout = new StringWriter();
        fmt.Write(envelope, stdout, new StringWriter());

        // Plain mode: just the data JSON, no envelope wrapper
        await Assert.That(stdout.ToString()).Contains("1");
        await Assert.That(stdout.ToString()).DoesNotContain("\"ok\"");
    }

    [Test]
    public async Task JsonOutputFormatter_JsonMode_WritesEnvelopeWithData()
    {
        var fmt      = new JsonOutputFormatter(plain: false);
        var envelope = ResponseEnvelopeFactory.Success("cmd", new { x = 1 }, 10);

        var stdout = new StringWriter();
        fmt.Write(envelope, stdout, new StringWriter());

        var output = stdout.ToString();
        // JSON mode wraps the result in an envelope; "data" key is preserved
        // Note: "ok": true and "command" are intentionally stripped by the compactor
        // (ok:true is redundant, command is always dropped as metadata noise)
        await Assert.That(output).Contains("\"data\"");
        await Assert.That(output).Contains("\"x\"");
        // Plain mode would just write the raw value without the envelope
        await Assert.That(output).DoesNotContain("\"ok\"");
    }
}
