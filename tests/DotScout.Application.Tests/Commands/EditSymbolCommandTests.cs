using DotScout.Application.Commands.Symbol;

namespace DotScout.Application.Tests.Commands;

public class EditSymbolCommandTests
{
    [Test]
    public async Task EditSymbolCommand_DefaultKeepTriviaTrue()
    {
        var cmd = new EditSymbolCommand("file.cs", "Method", null, "content");
        await Assert.That(cmd.KeepTrivia).IsTrue();
    }

    [Test]
    public async Task EditSymbolCommand_CanSetReplaceTrivia()
    {
        var cmd = new EditSymbolCommand("file.cs", "Method", null, "content", KeepTrivia: false);
        await Assert.That(cmd.KeepTrivia).IsFalse();
    }

    [Test]
    public async Task EditSymbolCommand_DryRunDefaultFalse()
    {
        var cmd = new EditSymbolCommand("file.cs", "Method", null, "content");
        await Assert.That(cmd.DryRun).IsFalse();
    }

    [Test]
    public async Task EditSymbolCommand_CanSetDryRun()
    {
        var cmd = new EditSymbolCommand("file.cs", "Method", null, "content", DryRun: true);
        await Assert.That(cmd.DryRun).IsTrue();
    }
}
