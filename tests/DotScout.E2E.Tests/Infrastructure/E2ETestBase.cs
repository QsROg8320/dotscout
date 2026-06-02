using DotScout.Application;
using DotScout.Domain.Ports;
using DotScout.Infrastructure;
using LiteBus.Commands.Abstractions;
using LiteBus.Queries.Abstractions;
using Microsoft.Extensions.DependencyInjection;

namespace DotScout.E2E.Tests.Infrastructure;

/// <summary>
/// Base class for E2E tests. Each test gets its own isolated copy of RichProject.
/// The copy is created in [Before(Test)] and deleted in [After(Test)].
/// </summary>
public abstract class E2ETestBase
{
    private static readonly string FixtureSource = Path.GetFullPath(
        Path.Combine(AppContext.BaseDirectory,
            "..", "..", "..", "..", "..", "tests", "Fixtures", "RichProject"));

    protected string ProjectDir { get; private set; } = "";
    protected string ProjectFile { get; private set; } = "";
    private ServiceProvider? _services;

    protected IQueryMediator QueryMediator => _services!.GetRequiredService<IQueryMediator>();
    protected ICommandMediator CommandMediator => _services!.GetRequiredService<ICommandMediator>();

    [Before(Test)]
    public void SetupTest()
    {
        // Each test gets its own unique temp directory
        ProjectDir = Path.Combine(Path.GetTempPath(), $"dotscout_e2e_{Guid.NewGuid():N}");
        CopyDirectory(FixtureSource, ProjectDir);
        ProjectFile = Path.Combine(ProjectDir, "RichProject.csproj");

        // Build DI container
        var services = new ServiceCollection();
        services.AddApplication();
        // Use the per-test ProjectDir so parallel tests never share the same cache file.
        services.AddInfrastructure(Path.Combine(ProjectDir, ".dotscout", "cache"));
        _services = services.BuildServiceProvider();

        // Configure workspace to point to the temp project
        var workspaceProvider = _services.GetRequiredService<IWorkspaceProvider>();
        workspaceProvider.Configure(ProjectFile, isSolution: false);
    }

    [After(Test)]
    public void TeardownTest()
    {
        _services?.Dispose();
        try { if (Directory.Exists(ProjectDir)) Directory.Delete(ProjectDir, recursive: true); }
        catch { /* best effort cleanup */ }
    }

    /// <summary>Get absolute path to a file in the temp project directory.</summary>
    protected string ProjectPath(string relativePath) =>
        Path.Combine(ProjectDir, relativePath.Replace('/', Path.DirectorySeparatorChar));

    /// <summary>Read a file from the temp project directory.</summary>
    protected Task<string> ReadProjectFileAsync(string relativePath) =>
        File.ReadAllTextAsync(ProjectPath(relativePath));

    /// <summary>
    /// Returns true when Microsoft.CodeAnalysis.Workspaces.MSBuild is loadable at runtime.
    /// This assembly is loaded dynamically by MSBuildLocator and is not copied to the output
    /// directory by the build. Some CI environments and dev setups may not have it available.
    /// </summary>
    protected static bool IsRoslynWorkspaceAvailable()
    {
        try
        {
            var asm = System.Reflection.Assembly.Load(
                "Microsoft.CodeAnalysis.Workspaces.MSBuild, Version=5.3.0.0, " +
                "Culture=neutral, PublicKeyToken=31bf3856ad364e35");
            return asm != null;
        }
        catch
        {
            return false;
        }
    }

    private static void CopyDirectory(string source, string dest)
    {
        Directory.CreateDirectory(dest);
        foreach (var file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
        {
            var rel = Path.GetRelativePath(source, file);
            var destFile = Path.Combine(dest, rel);
            Directory.CreateDirectory(Path.GetDirectoryName(destFile)!);
            File.Copy(file, destFile, overwrite: true);
        }
    }
}
