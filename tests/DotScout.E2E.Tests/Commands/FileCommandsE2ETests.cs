using DotScout.Application.Commands.File;
using DotScout.Application.Queries.File;
using DotScout.E2E.Tests.Infrastructure;

namespace DotScout.E2E.Tests.Commands;

public class FileCommandsE2ETests : E2ETestBase
{
    // ── file read ──────────────────────────────────────────────────────────────

    [Test]
    public async Task FileRead_WholeFile_ReturnsAllLines()
    {
        var result = await QueryMediator.QueryAsync(
            new ReadFileQuery(ProjectPath("Services/OrderService.cs"), null, null, null, null));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value.TotalLines).IsGreaterThan(0);
        await Assert.That(result.Value.Lines).IsNotEmpty();
        await Assert.That(result.Value.Lines[0].LineNumber).IsEqualTo(1);
    }

    [Test]
    public async Task FileRead_WithRange_ReturnsCorrectLines()
    {
        var result = await QueryMediator.QueryAsync(
            new ReadFileQuery(ProjectPath("Services/OrderService.cs"), 1, 3, null, null));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value.Lines.Count).IsEqualTo(3);
        await Assert.That(result.Value.FromLine).IsEqualTo(1);
        await Assert.That(result.Value.ToLine).IsEqualTo(3);
    }

    [Test]
    public async Task FileRead_WithPage_ReturnsPagedLines()
    {
        var result = await QueryMediator.QueryAsync(
            new ReadFileQuery(ProjectPath("Services/OrderService.cs"), null, null, 1, 5));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value.Lines.Count).IsLessThanOrEqualTo(5);
        await Assert.That(result.Value.FromLine).IsEqualTo(1);
    }

    [Test]
    public async Task FileRead_NonExistentFile_ReturnsFail()
    {
        var result = await QueryMediator.QueryAsync(
            new ReadFileQuery(ProjectPath("NonExistent.cs"), null, null, null, null));

        await Assert.That(result.IsFailed).IsTrue();
        await Assert.That(result.Errors[0].Message).Contains("not found");
    }

    [Test]
    public async Task FileRead_LineNumbers_StartAtOne()
    {
        var result = await QueryMediator.QueryAsync(
            new ReadFileQuery(ProjectPath("Models/Order.cs"), null, null, null, null));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value.Lines.First().LineNumber).IsEqualTo(1);
        for (int i = 0; i < result.Value.Lines.Count - 1; i++)
            await Assert.That(result.Value.Lines[i + 1].LineNumber)
                .IsEqualTo(result.Value.Lines[i].LineNumber + 1);
    }

    // ── file list ──────────────────────────────────────────────────────────────

    [Test]
    public async Task FileList_ProjectDir_ReturnsCsFiles()
    {
        var result = await QueryMediator.QueryAsync(
            new ListFilesQuery(ProjectDir, null, 0, 100));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value.Files).IsNotEmpty();
        await Assert.That(result.Value.Files.All(f => f.Path.EndsWith(".cs"))).IsTrue();
    }

    [Test]
    public async Task FileList_ExcludesObjBin()
    {
        var result = await QueryMediator.QueryAsync(
            new ListFilesQuery(ProjectDir, null, 0, 100));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value.Files.Any(f => f.Path.Contains("\\obj\\") || f.Path.Contains("/obj/"))).IsFalse();
        await Assert.That(result.Value.Files.Any(f => f.Path.Contains("\\bin\\") || f.Path.Contains("/bin/"))).IsFalse();
    }

    [Test]
    public async Task FileList_WithPagination_ReturnsCorrectPage()
    {
        var page1 = await QueryMediator.QueryAsync(new ListFilesQuery(ProjectDir, null, 0, 2));
        var page2 = await QueryMediator.QueryAsync(new ListFilesQuery(ProjectDir, null, 2, 2));

        await Assert.That(page1.IsSuccess).IsTrue();
        await Assert.That(page1.Value.Files.Count).IsLessThanOrEqualTo(2);
        // Pages should not overlap
        if (page1.Value.Files.Any() && page2.Value.Files.Any())
            await Assert.That(page1.Value.Files[0].Path).IsNotEqualTo(page2.Value.Files[0].Path);
    }

    // ── file search ────────────────────────────────────────────────────────────

    [Test]
    public async Task FileSearch_LiteralPattern_FindsMatches()
    {
        var result = await QueryMediator.QueryAsync(
            new SearchFilesQuery(ProjectDir, "ProcessAsync", false, null, 0, 50));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value.Matches).IsNotEmpty();
        await Assert.That(result.Value.Matches.All(m => m.Context.Contains("ProcessAsync"))).IsTrue();
    }

    [Test]
    public async Task FileSearch_RegexPattern_FindsMatches()
    {
        var result = await QueryMediator.QueryAsync(
            new SearchFilesQuery(ProjectDir, "public.*Async", true, null, 0, 50));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value.Matches).IsNotEmpty();
    }

    [Test]
    public async Task FileSearch_NoMatches_ReturnsEmptyList()
    {
        var result = await QueryMediator.QueryAsync(
            new SearchFilesQuery(ProjectDir, "ZZZNOMATCHZZZ", false, null, 0, 50));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value.Matches).IsEmpty();
        await Assert.That(result.Value.Total).IsEqualTo(0);
    }

    [Test]
    public async Task FileSearch_Pagination_HasMore_WhenExceedsLimit()
    {
        // Use a common pattern that has many matches
        var result = await QueryMediator.QueryAsync(
            new SearchFilesQuery(ProjectDir, ".", true, null, 0, 1)); // dot matches everything

        await Assert.That(result.IsSuccess).IsTrue();
        if (result.Value.Total > 1)
        {
            await Assert.That(result.Value.HasMore).IsTrue();
            await Assert.That(result.Value.NextOffset).IsNotNull();
        }
    }

    // ── file write ────────────────────────────────────────────────────────────

    [Test]
    public async Task FileWrite_CreatesOrOverwritesFile()
    {
        var target = ProjectPath("Generated/NewFile.cs");
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);

        var result = await CommandMediator.SendAsync(
            new WriteFileCommand(target, "// generated\npublic class NewClass {}"));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(File.Exists(target)).IsTrue();
        var content = await File.ReadAllTextAsync(target);
        await Assert.That(content).Contains("NewClass");
    }

    [Test]
    public async Task FileWrite_OverwritesExisting()
    {
        var target = ProjectPath("Models/Order.cs");
        var original = await File.ReadAllTextAsync(target);

        await CommandMediator.SendAsync(new WriteFileCommand(target, "// overwritten"));
        var after = await File.ReadAllTextAsync(target);

        await Assert.That(after).IsEqualTo("// overwritten");
        // Restore
        await File.WriteAllTextAsync(target, original);
    }

    // ── file create ────────────────────────────────────────────────────────────

    [Test]
    public async Task FileCreate_Class_GeneratesCorrectContent()
    {
        var target = ProjectPath("Generated/MyService.cs");
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        var result = await CommandMediator.SendAsync(
            new CreateFileCommand(target, "class", "MyService", "RichProject.Generated"));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(File.Exists(target)).IsTrue();
        var content = result.Value.GeneratedContent;
        await Assert.That(content).Contains("public class MyService");
        await Assert.That(content).Contains("namespace RichProject.Generated");
    }

    [Test]
    [Arguments("interface", "interface")]
    [Arguments("enum", "enum")]
    [Arguments("record", "record")]
    [Arguments("struct", "struct")]
    public async Task FileCreate_AllKinds_Generate(string kind, string expectedKeyword)
    {
        var target = ProjectPath($"Generated/My{kind}.cs");
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        var result = await CommandMediator.SendAsync(
            new CreateFileCommand(target, kind, $"My{kind}", "RichProject"));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value.GeneratedContent).Contains(expectedKeyword);
    }
}
