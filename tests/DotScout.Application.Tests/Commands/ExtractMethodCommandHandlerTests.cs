using DotScout.Application.Commands.Refactor;
using DotScout.Domain.Entities;
using DotScout.Domain.Ports;
using DotScout.Domain.ValueObjects;
using FluentResults;
using NSubstitute;

namespace DotScout.Application.Tests.Commands;

public class ExtractMethodCommandHandlerTests
{
    private readonly ISymbolRepository _symbols = Substitute.For<ISymbolRepository>();
    private readonly IWorkspaceProvider _workspace = Substitute.For<IWorkspaceProvider>();
    private readonly ICompileChecker _checker = Substitute.For<ICompileChecker>();
    private readonly ExtractMethodCommandHandler _handler;

    public ExtractMethodCommandHandlerTests()
    {
        _handler = new ExtractMethodCommandHandler(_symbols, _workspace, _checker);
    }

    [Test]
    public async Task HandleAsync_NonExistentFile_ReturnsFail()
    {
        var command = new ExtractMethodCommand("nonexistent.cs", 1, 5, "NewMethod");
        var result = await _handler.HandleAsync(command, CancellationToken.None);
        await Assert.That(result.IsFailed).IsTrue();
        await Assert.That(result.Errors[0].Message).Contains("not found");
    }

    [Test]
    public async Task HandleAsync_DryRun_DoesNotCheckCompile()
    {
        // Use a real file path that exists
        var tmpFile = Path.GetTempFileName();
        await File.WriteAllTextAsync(tmpFile, "// placeholder");
        try
        {
            var extracted = new ExtractMethodResult(
                tmpFile, true, false,
                new ExtractedMethod("Test", "private void Test()", 10, "private void Test() {}"),
                new CallSiteReplacement(5, "original", "Test();"),
                "diff...", []);

            _symbols.ExtractMethodAsync(
                Arg.Any<FilePath>(), Arg.Any<int>(), Arg.Any<int>(),
                Arg.Any<string>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
                .Returns(extracted);

            var command = new ExtractMethodCommand(tmpFile, 5, 7, "Test", DryRun: true);
            var result = await _handler.HandleAsync(command, CancellationToken.None);

            await Assert.That(result.IsSuccess).IsTrue();
            await Assert.That(result.Value.DryRun).IsTrue();
            await _checker.DidNotReceive()
                .CheckFileAsync(Arg.Any<FilePath>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
        }
        finally { File.Delete(tmpFile); }
    }

    [Test]
    public async Task HandleAsync_RepositoryThrows_ReturnsFail()
    {
        var tmpFile = Path.GetTempFileName();
        await File.WriteAllTextAsync(tmpFile, "// placeholder");
        try
        {
            _symbols.ExtractMethodAsync(
                Arg.Any<FilePath>(), Arg.Any<int>(), Arg.Any<int>(),
                Arg.Any<string>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
                .Returns<ExtractMethodResult>(_ => throw new InvalidOperationException("No statements found"));

            var command = new ExtractMethodCommand(tmpFile, 1, 2, "Bad");
            var result = await _handler.HandleAsync(command, CancellationToken.None);

            await Assert.That(result.IsFailed).IsTrue();
            await Assert.That(result.Errors[0].Message).Contains("No statements found");
        }
        finally { File.Delete(tmpFile); }
    }
}
