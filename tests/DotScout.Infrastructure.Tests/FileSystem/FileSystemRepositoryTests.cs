using DotScout.Domain.ValueObjects;
using DotScout.Infrastructure.FileSystem;

namespace DotScout.Infrastructure.Tests.FileSystem;

public class FileSystemRepositoryTests
{
    private readonly FileSystemRepository _repo;
    private readonly string _sampleFile;

    public FileSystemRepositoryTests()
    {
        _repo = new FileSystemRepository();
        _sampleFile = Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory,
            "..", "..", "..", "..", "..", "tests",
            "Fixtures", "SampleProject", "SampleClass.cs"));
    }

    [Test]
    public async Task ReadLinesAsync_WholeFile_ReturnsAllLines()
    {
        if (!File.Exists(_sampleFile)) return;

        var lines = await _repo.ReadLinesAsync(new FilePath(_sampleFile), null, null);

        await Assert.That(lines.Count).IsGreaterThan(0);
        await Assert.That(lines[0].LineNumber).IsEqualTo(1);
    }

    [Test]
    public async Task ReadLinesAsync_Range_ReturnsCorrectLines()
    {
        if (!File.Exists(_sampleFile)) return;

        var lines = await _repo.ReadLinesAsync(new FilePath(_sampleFile), 1, 3);

        await Assert.That(lines.Count).IsEqualTo(3);
        await Assert.That(lines[0].LineNumber).IsEqualTo(1);
        await Assert.That(lines[2].LineNumber).IsEqualTo(3);
    }

    [Test]
    public async Task GetLineTotalAsync_ReturnsCorrectCount()
    {
        if (!File.Exists(_sampleFile)) return;

        var total = await _repo.GetLineTotalAsync(new FilePath(_sampleFile));
        await Assert.That(total).IsGreaterThan(0);
    }

    [Test]
    public async Task SearchAsync_FindsPattern()
    {
        if (!File.Exists(_sampleFile)) return;

        var dir = Path.GetDirectoryName(_sampleFile)!;
        var (matches, total) = await _repo.SearchAsync(dir, "SampleClass", false, "*.cs", 0, 50);

        await Assert.That(total).IsGreaterThan(0);
        await Assert.That(matches[0].Context).Contains("SampleClass");
    }

    [Test]
    public async Task WriteFileAsync_WritesAndReads()
    {
        var tmp = Path.Combine(Path.GetTempPath(), $"dotscout_test_{Guid.NewGuid()}.cs");
        try
        {
            await _repo.WriteFileAsync(new FilePath(tmp), "// test content");
            var lines = await _repo.ReadLinesAsync(new FilePath(tmp), null, null);
            await Assert.That(lines.Count).IsEqualTo(1);
            await Assert.That(lines[0].Text).IsEqualTo("// test content");
        }
        finally
        {
            if (File.Exists(tmp)) File.Delete(tmp);
        }
    }
}
