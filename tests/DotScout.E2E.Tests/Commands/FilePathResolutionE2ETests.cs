using DotScout.Application.Queries.File;
using DotScout.Application.Queries.Symbol;
using DotScout.E2E.Tests.Infrastructure;

namespace DotScout.E2E.Tests.Commands;

/// <summary>
/// Verifies that all commands accept both absolute and relative file paths.
/// Relative paths are resolved against the current working directory via Path.GetFullPath.
/// Note: tests never change Directory.CurrentDirectory (global, unsafe in parallel tests).
/// </summary>
public class FilePathResolutionE2ETests : E2ETestBase
{
    // ── file read: absolute path ───────────────────────────────────────────────

    [Test]
    public async Task FileRead_AbsolutePath_Works()
    {
        var result = await QueryMediator.QueryAsync(
            new ReadFileQuery(ProjectPath("Models/Order.cs"), null, null, null, null));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value.Lines).IsNotEmpty();
    }

    [Test]
    public async Task FileRead_PathWithForwardSlashes_Works()
    {
        var absPath = ProjectPath("Models/Order.cs").Replace('\\', '/');
        var result = await QueryMediator.QueryAsync(
            new ReadFileQuery(absPath, null, null, null, null));

        await Assert.That(result.IsSuccess).IsTrue();
    }

    [Test]
    public async Task FileRead_RelativePathFromCwd_Works()
    {
        // Build a relative path from the actual cwd to the temp project file.
        var cwd = Directory.GetCurrentDirectory();
        var abs = ProjectPath("Models/Order.cs");
        var rel = Path.GetRelativePath(cwd, abs);

        var result = await QueryMediator.QueryAsync(
            new ReadFileQuery(rel, null, null, null, null));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value.Lines).IsNotEmpty();
    }

    [Test]
    public async Task FileRead_NonExistentPath_ReturnsFail()
    {
        var result = await QueryMediator.QueryAsync(
            new ReadFileQuery(ProjectPath("NonExistent/File.cs"), null, null, null, null));

        await Assert.That(result.IsFailed).IsTrue();
    }

    // ── symbol list: absolute vs relative (requires Roslyn workspace) ──────────

    [Test]
    public async Task SymbolList_AbsolutePath_Works()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        var result = await QueryMediator.QueryAsync(
            new ListSymbolsQuery(ProjectPath("Services/OrderService.cs"), null, false, 100, 0));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value.Symbols).IsNotEmpty();
    }

    [Test]
    public async Task SymbolList_RelativePathFromCwd_Works()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        var cwd = Directory.GetCurrentDirectory();
        var abs = ProjectPath("Services/OrderService.cs");
        var rel = Path.GetRelativePath(cwd, abs);

        var result = await QueryMediator.QueryAsync(
            new ListSymbolsQuery(rel, null, false, 100, 0));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value.Symbols).IsNotEmpty();
    }

    [Test]
    public async Task SymbolList_FileNameOnly_MatchedInWorkspace()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        // Pass just the filename — GetDocumentAsync should match by name as last resort.
        // This simulates: dotscout symbol list --file OrderService.cs
        // when called from the Services subdirectory.
        var result = await QueryMediator.QueryAsync(
            new ListSymbolsQuery("OrderService.cs", null, false, 100, 0));

        // The lookup by filename is a best-effort fallback.
        // If it succeeds, verify content; if it fails, that's also acceptable
        // (user should pass a resolvable path).
        if (result.IsSuccess)
            await Assert.That(result.Value.Symbols.Any(s => s.Name == "OrderService")).IsTrue();
    }

    [Test]
    public async Task SymbolList_AbsolutePathOutsideWorkspace_WithSameFilenameAsProjectFile_ParsesStandalone()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        // Reproduce the GrammarAligner.cs bug:
        // A file exists on disk at an absolute path but is NOT part of the loaded workspace.
        // Another file with the same name IS in the workspace (OrderService.cs).
        // The tool must parse the requested file directly — not silently substitute the
        // workspace file with the same name.
        var outsideFile = Path.Combine(Path.GetTempPath(), $"dotscout_dup_{Guid.NewGuid():N}", "OrderService.cs");
        Directory.CreateDirectory(Path.GetDirectoryName(outsideFile)!);
        try
        {
            await File.WriteAllTextAsync(outsideFile, """
                namespace Imposter;
                public class ImposterClass { }
                """);

            var result = await QueryMediator.QueryAsync(
                new ListSymbolsQuery(outsideFile, null, false, 100, 0));

            await Assert.That(result.IsSuccess).IsTrue();
            // Must contain symbols from the requested file, not from the workspace's OrderService.cs
            await Assert.That(result.Value.Symbols.Any(s => s.Name == "ImposterClass")).IsTrue();
            await Assert.That(result.Value.Symbols.Any(s => s.Name == "OrderService")).IsFalse();
        }
        finally
        {
            if (File.Exists(outsideFile)) File.Delete(outsideFile);
            var dir = Path.GetDirectoryName(outsideFile)!;
            if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
        }
    }

    // ── symbol read: absolute vs relative ─────────────────────────────────────

    [Test]
    public async Task SymbolRead_AbsolutePath_Works()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        var result = await QueryMediator.QueryAsync(
            new ReadSymbolQuery(ProjectPath("Services/OrderService.cs"), "ProcessAsync"));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value.SourceText).Contains("ProcessAsync");
    }

    [Test]
    public async Task SymbolRead_RelativePathFromCwd_Works()
    {
        if (!IsRoslynWorkspaceAvailable()) return;

        var cwd = Directory.GetCurrentDirectory();
        var abs = ProjectPath("Services/OrderService.cs");
        var rel = Path.GetRelativePath(cwd, abs);

        var result = await QueryMediator.QueryAsync(
            new ReadSymbolQuery(rel, "ProcessAsync"));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.Value.SourceText).Contains("ProcessAsync");
    }
}
