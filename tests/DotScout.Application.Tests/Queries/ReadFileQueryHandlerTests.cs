using DotScout.Application.Queries.File;
using DotScout.Domain.Entities;
using DotScout.Domain.Ports;
using DotScout.Domain.ValueObjects;
using NSubstitute;

namespace DotScout.Application.Tests.Queries;

public class ReadFileQueryHandlerTests
{
    private readonly IFileRepository _fileRepo = Substitute.For<IFileRepository>();
    private readonly ReadFileQueryHandler _handler;

    public ReadFileQueryHandlerTests()
    {
        _handler = new ReadFileQueryHandler(_fileRepo);
    }

    [Test]
    public async Task HandleAsync_FileNotFound_ReturnsFail()
    {
        var query = new ReadFileQuery("nonexistent_file_that_does_not_exist.cs", null, null, null, null);
        var result = await _handler.HandleAsync(query, CancellationToken.None);
        await Assert.That(result.IsFailed).IsTrue();
        await Assert.That(result.Errors[0].Message).Contains("not found");
    }

    [Test]
    public async Task HandleAsync_ValidFile_ReturnsLines()
    {
        // Use the SampleProject file which exists on disk
        var sampleFile = Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory,
            "..", "..", "..", "..", "..", "tests",
            "Fixtures", "SampleProject", "SampleClass.cs"));

        if (!File.Exists(sampleFile))
        {
            // Skip if fixture not found
            return;
        }

        var lines = new List<LineEntry> { new(1, "namespace SampleProject;") };
        _fileRepo.GetLineTotalAsync(Arg.Any<FilePath>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(33));
        _fileRepo.ReadLinesAsync(
            Arg.Any<FilePath>(), Arg.Any<int?>(), Arg.Any<int?>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<LineEntry>>(lines));

        var query = new ReadFileQuery(sampleFile, 1, 1, null, null);
        var result = await _handler.HandleAsync(query, CancellationToken.None);

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value.TotalLines).IsEqualTo(33);
    }
}
