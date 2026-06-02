using DotScout.Infrastructure.Roslyn;

namespace DotScout.Cli.Output;

public static class ExceptionMapper
{
    public static ErrorDto Map(Exception ex) => ex switch
    {
        WorkspaceLoadException wle when wle.ErrorCode == "PROJECT_NOT_FOUND" => new ErrorDto(
            "PROJECT_NOT_FOUND",
            wle.Message,
            Hint: "Navigate to a .NET project or run:",
            InstallCommand: "dotscout config init"),

        WorkspaceLoadException wle => new ErrorDto(
            wle.ErrorCode,
            wle.Message,
            Hint: "Restore NuGet packages:",
            InstallCommand: "dotnet restore",
            Details: new { workspaceDiagnostics = wle.WorkspaceDiagnostics }),

        InvalidOperationException ioe when ioe.Message.Contains("MSBuild") => new ErrorDto(
            "MSBUILD_NOT_FOUND",
            "MSBuild not found. An installed .NET SDK is required.",
            Hint: "Install the .NET SDK:",
            InstallCommand: "winget install Microsoft.DotNet.SDK.9",
            LearnMore: "https://dot.net/download"),

        _ => new ErrorDto("INTERNAL_ERROR", ex.Message)
    };
}
