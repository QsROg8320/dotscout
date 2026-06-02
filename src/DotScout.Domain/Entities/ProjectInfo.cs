namespace DotScout.Domain.Entities;

public record ProjectInfo(
    string ProjectFile,
    string? TargetFramework,
    string? LangVersion,
    string? Nullable,
    IReadOnlyList<PackageRef> Packages,
    IReadOnlyList<ProjectRef> ProjectRefs);

public record PackageRef(string Name, string Version);
public record ProjectRef(string Name, string RelativePath);
