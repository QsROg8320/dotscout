using DotScout.Domain.Entities;

namespace DotScout.Domain.Ports;

public interface IWorkspaceProvider
{
    bool IsLoaded { get; }
    IReadOnlyList<string> WorkspaceDiagnostics { get; }
    void Configure(string targetPath, bool isSolution);
    Task EnsureLoadedAsync(CancellationToken ct = default);
    Task InvalidateAsync(CancellationToken ct = default);
    Task<ProjectInfo> GetProjectInfoAsync(string? projectFile, CancellationToken ct = default);
    Task<SolutionStructure> GetSolutionStructureAsync(CancellationToken ct = default);
}
