namespace DotScout.Application.Common;

/// <summary>
/// Centralizes all structured error/warning objects for known infrastructure issues.
/// Each method corresponds to a specific error code documented in the plan.
/// </summary>
public static class DiagnosticsHelper
{
    public static AppError MsBuildNotFound() => new(
        "MSBUILD_NOT_FOUND",
        "MSBuild not found. An installed .NET SDK is required for the Roslyn workspace.",
        hint: "Install the .NET SDK:",
        installCommand: "winget install Microsoft.DotNet.SDK.9",
        learnMore: "https://dot.net/download");

    public static AppError SdkVersionMismatch(string required, string installed) => new(
        "SDK_VERSION_MISMATCH",
        $"Project requires .NET SDK {required}, but installed version is {installed}.",
        hint: "Install the required SDK version or update global.json:",
        installCommand: "winget install Microsoft.DotNet.SDK.9",
        details: new { requiredVersion = required, installedVersion = installed });

    public static AppError PackagesNotRestored(IReadOnlyList<string> workspaceDiagnostics) => new(
        "PACKAGES_NOT_RESTORED",
        "Workspace loaded with errors: project dependencies not found.",
        hint: "Restore NuGet packages:",
        installCommand: "dotnet restore",
        details: new { workspaceDiagnostics });

    public static AppError WorkspaceLoadFailed(string message) => new(
        "WORKSPACE_LOAD_ERROR",
        message,
        hint: "Check that the project builds: dotnet build");

    public static AppError ILSpyNotFound() => new(
        "ILSPY_NOT_FOUND",
        "Type not found in any referenced assembly. Ensure the project is built.",
        hint: "Restore packages and rebuild:",
        installCommand: "dotnet restore && dotnet build",
        learnMore: "https://github.com/icsharpcode/ILSpy");

    public static AppError AmbiguousProject(IReadOnlyList<string> candidates) => new(
        "AMBIGUOUS_PROJECT",
        $"Found {candidates.Count} .csproj files. Specify --project or create dotscout.json.",
        hint: "Create a config file: dotscout config init --project <path>",
        details: new { candidates });

    public static AppError ProjectNotFound() => new(
        "PROJECT_NOT_FOUND",
        "No .sln or .csproj file found. Navigate to a .NET project directory.",
        hint: "Create a project or navigate to an existing one:",
        installCommand: "dotnet new sln");

    public static QueryWarning EditorConfigNotFound() => new(
        "EDITORCONFIG_NOT_FOUND",
        ".editorconfig not found — naming rules check is unavailable.",
        Hint: "Create .editorconfig with rules for C#:",
        InstallCommand: "dotnet new editorconfig",
        LearnMore: "https://learn.microsoft.com/en-us/dotnet/fundamentals/code-analysis/code-style-rule-options");

    public static QueryWarning AnalyzersNotFound() => new(
        "ANALYZERS_NOT_FOUND",
        "Package Microsoft.CodeAnalysis.NetAnalyzers not found in project. Some rules are unavailable.",
        Hint: "Add to .csproj: <PackageReference Include=\"Microsoft.CodeAnalysis.NetAnalyzers\" Version=\"*\" PrivateAssets=\"all\" />");
}
