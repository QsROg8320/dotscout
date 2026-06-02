namespace DotScout.Domain.Entities;

public record SolutionStructure(
    string? SolutionFile,
    IReadOnlyList<ProjectSummary> Projects);

public record ProjectSummary(
    string Name,
    string ProjectFile,
    int FileCount,
    IReadOnlyList<string> Files);
