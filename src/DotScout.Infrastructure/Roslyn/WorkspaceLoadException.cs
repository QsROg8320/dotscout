namespace DotScout.Infrastructure.Roslyn;

public sealed class WorkspaceLoadException : Exception
{
    public string ErrorCode { get; }
    public IReadOnlyList<string> WorkspaceDiagnostics { get; }

    public WorkspaceLoadException(string errorCode, IReadOnlyList<string> diagnostics, bool isNotFound = false)
        : base(isNotFound
            ? "No .sln or .csproj file found."
            : $"Workspace failed to load: {string.Join("; ", diagnostics.Take(3))}")
    {
        ErrorCode = errorCode;
        WorkspaceDiagnostics = diagnostics;
    }
}
