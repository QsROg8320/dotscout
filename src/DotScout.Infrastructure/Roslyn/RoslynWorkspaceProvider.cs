using DotScout.Domain.Ports;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.MSBuild;
using System.Xml.Linq;
using DomainProjectInfo = DotScout.Domain.Entities.ProjectInfo;
using DomainSolutionStructure = DotScout.Domain.Entities.SolutionStructure;
using DomainProjectSummary = DotScout.Domain.Entities.ProjectSummary;
using DomainPackageRef = DotScout.Domain.Entities.PackageRef;
using DomainProjectRef = DotScout.Domain.Entities.ProjectRef;

namespace DotScout.Infrastructure.Roslyn;

internal sealed class RoslynWorkspaceProvider : IWorkspaceProvider, IDisposable
{
    private readonly WorkspaceCache _cache;
    // Stored as IDisposable so Dispose() never triggers loading of
    // Microsoft.CodeAnalysis.Workspaces.MSBuild.dll via JIT type resolution.
    // The actual MSBuildWorkspace creation lives in LoadAsync() which is JIT-compiled
    // only when a workspace operation is actually invoked.
    private IDisposable? _workspaceDisposable;
    private Solution? _solution;
    private readonly SemaphoreSlim _lock = new(1, 1);
    private string? _targetPath;
    private bool _isSolution;
    private IReadOnlyList<string> _workspaceDiagnostics = [];

    public bool IsLoaded => _solution != null;
    public IReadOnlyList<string> WorkspaceDiagnostics => _workspaceDiagnostics;

    public RoslynWorkspaceProvider(WorkspaceCache cache)
    {
        _cache = cache;
    }

    public void Configure(string targetPath, bool isSolution)
    {
        _targetPath = targetPath;
        _isSolution = isSolution;
    }

    public async Task EnsureLoadedAsync(CancellationToken ct = default)
    {
        if (_solution != null) return;
        await _lock.WaitAsync(ct);
        try
        {
            if (_solution != null) return;
            await LoadAsync(ct);
        }
        finally { _lock.Release(); }
    }

    public async Task InvalidateAsync(CancellationToken ct = default)
    {
        await _lock.WaitAsync(ct);
        try
        {
            _solution = null;
            try { _workspaceDisposable?.Dispose(); } catch { }
            _workspaceDisposable = null;
            _cache.Invalidate();
        }
        finally { _lock.Release(); }
    }

    public async Task<Solution> GetSolutionAsync(CancellationToken ct = default)
    {
        await EnsureLoadedAsync(ct);
        return _solution ?? throw new InvalidOperationException(
            "No project loaded. Run 'dotscout config init' or navigate to a .NET project directory.");
    }

    private async Task LoadAsync(CancellationToken ct)
    {
        if (_targetPath == null)
            throw new WorkspaceLoadException(
                "PROJECT_NOT_FOUND",
                ["No .sln or .csproj file found. Navigate to a .NET project directory or run 'dotscout config init'."],
                isNotFound: true);

        MsBuildRegistration.ThrowIfNotRegistered();

        // MSBuildWorkspace is referenced ONLY in this method.
        // This keeps it out of Dispose() so the JIT does not trigger loading
        // Microsoft.CodeAnalysis.Workspaces.MSBuild.dll when registration failed.
        await LoadWorkspaceAsync(ct);
    }

    // Separate method so MSBuildWorkspace type is isolated from Dispose()
    [System.Runtime.CompilerServices.MethodImpl(
        System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private async Task LoadWorkspaceAsync(CancellationToken ct)
    {
        // Check for SDK version mismatch via global.json (warning only)
        CheckSdkVersionMismatch(_targetPath!);

        var ws = MSBuildWorkspace.Create();
        _workspaceDisposable = ws;
        ws.RegisterWorkspaceFailedHandler(e =>
            Console.Error.WriteLine($"[workspace warning] {e.Diagnostic.Message}"));

        if (_isSolution)
            _solution = await ws.OpenSolutionAsync(_targetPath!, cancellationToken: ct);
        else
        {
            var project = await ws.OpenProjectAsync(_targetPath!, cancellationToken: ct);
            _solution = project.Solution;
        }

        var diags = ws.Diagnostics.Select(d => d.Message).ToList();
        _workspaceDiagnostics = diags;

        // Check for critical failures
        var criticalErrors = ws.Diagnostics
            .Where(d => d.Kind == WorkspaceDiagnosticKind.Failure)
            .ToList();
        if (criticalErrors.Any() && _solution?.Projects.All(p => !p.Documents.Any()) == true)
        {
            var messages = criticalErrors.Select(d => d.Message).ToList();
            throw new WorkspaceLoadException("PACKAGES_NOT_RESTORED", messages);
        }

        var root = Path.GetDirectoryName(_targetPath)!;
        _cache.Save(root);
    }

    private void CheckSdkVersionMismatch(string targetPath)
    {
        var dir = Path.GetDirectoryName(targetPath)!;
        var current = new DirectoryInfo(dir);
        while (current != null)
        {
            var globalJson = Path.Combine(current.FullName, "global.json");
            if (File.Exists(globalJson))
            {
                try
                {
                    var json = File.ReadAllText(globalJson);
                    using var doc = System.Text.Json.JsonDocument.Parse(json);
                    if (doc.RootElement.TryGetProperty("sdk", out var sdk) &&
                        sdk.TryGetProperty("version", out var ver))
                    {
                        var required = ver.GetString();
                        var installed = Microsoft.Build.Locator.MSBuildLocator
                            .QueryVisualStudioInstances()
                            .OrderByDescending(i => i.Version)
                            .FirstOrDefault()?.Version.ToString();

                        if (!string.IsNullOrEmpty(required) && !string.IsNullOrEmpty(installed)
                            && !installed.StartsWith(required.TrimEnd('.', '*', 'x', 'X')))
                        {
                            // SDK mismatch detected — warn via workspace diagnostics but allow loading to continue
                            var existing = _workspaceDiagnostics.ToList();
                            existing.Insert(0, $"SDK_VERSION_MISMATCH: project requires {required}, installed {installed}");
                            _workspaceDiagnostics = existing;
                        }
                    }
                }
                catch { /* non-critical */ }
                break;
            }
            current = current.Parent;
        }
    }

    public async Task<DomainProjectInfo> GetProjectInfoAsync(string? projectFile, CancellationToken ct = default)
    {
        await EnsureLoadedAsync(ct);
        var file = projectFile ?? _targetPath;
        if (file == null || !File.Exists(file))
            return new DomainProjectInfo(file ?? "", null, null, null, [], []);

        // Only parse .csproj files (not .sln)
        if (!file.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase))
        {
            // Try to find first project in solution
            var solution = await GetSolutionAsync(ct);
            file = solution.Projects.FirstOrDefault()?.FilePath ?? file;
            if (!File.Exists(file))
                return new DomainProjectInfo(file, null, null, null, [], []);
        }

        var xml = XDocument.Load(file);
        var ns = xml.Root?.Name.Namespace ?? XNamespace.None;

        string? tfm = xml.Descendants(ns + "TargetFramework").FirstOrDefault()?.Value
                   ?? xml.Descendants(ns + "TargetFrameworks").FirstOrDefault()?.Value;
        string? langVersion = xml.Descendants(ns + "LangVersion").FirstOrDefault()?.Value;
        string? nullable = xml.Descendants(ns + "Nullable").FirstOrDefault()?.Value;

        var packages = xml.Descendants(ns + "PackageReference")
            .Select(e => new DomainPackageRef(
                e.Attribute("Include")?.Value ?? "",
                e.Attribute("Version")?.Value ?? e.Element(ns + "Version")?.Value ?? ""))
            .Where(p => !string.IsNullOrEmpty(p.Name))
            .ToList();

        var projectRefs = xml.Descendants(ns + "ProjectReference")
            .Select(e =>
            {
                var path = e.Attribute("Include")?.Value ?? "";
                return new DomainProjectRef(Path.GetFileNameWithoutExtension(path), path);
            })
            .Where(p => !string.IsNullOrEmpty(p.Name))
            .ToList();

        return new DomainProjectInfo(file, tfm, langVersion, nullable, packages, projectRefs);
    }

    public async Task<DomainSolutionStructure> GetSolutionStructureAsync(CancellationToken ct = default)
    {
        await EnsureLoadedAsync(ct);
        var solution = await GetSolutionAsync(ct);

        var projects = solution.Projects.Select(p =>
        {
            var files = p.Documents
                .Where(d => d.FilePath != null)
                .Select(d => d.FilePath!)
                .OrderBy(f => f)
                .ToList();
            return new DomainProjectSummary(p.Name, p.FilePath ?? "", files.Count, files);
        }).ToList();

        return new DomainSolutionStructure(solution.FilePath, projects);
    }

    public void Dispose()
    {
        // _workspaceDisposable is IDisposable — no MSBuild assembly reference here.
        try { _workspaceDisposable?.Dispose(); } catch { }
        _lock.Dispose();
    }
}
