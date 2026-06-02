using System.Text.Json.Serialization;

namespace DotScout.Cli.Configuration;

public sealed class CliConfig
{
    [JsonPropertyName("projectFile")]
    public string? ProjectFile { get; init; }

    [JsonPropertyName("solutionFile")]
    public string? SolutionFile { get; init; }

    [JsonPropertyName("msbuildPath")]
    public string? MsBuildPath { get; init; }

    [JsonPropertyName("cacheDir")]
    public string CacheDir { get; init; } = ".dotscout/cache";

    [JsonPropertyName("output")]
    public OutputConfig Output { get; init; } = new();

    [JsonPropertyName("compilation")]
    public CompilationConfig Compilation { get; init; } = new();

    [JsonPropertyName("decompiler")]
    public DecompilerConfig Decompiler { get; init; } = new();

    [JsonPropertyName("mcp")]
    public McpConfig Mcp { get; init; } = new();

    // Resolved absolute path to project root (directory of config file or cwd)
    [JsonIgnore]
    public string ProjectRoot { get; set; } = Directory.GetCurrentDirectory();

    // Resolved absolute path to solution or project file
    [JsonIgnore]
    public string? ResolvedTargetPath { get; set; }
}

public sealed class OutputConfig
{
    [JsonPropertyName("format")]
    public string Format { get; init; } = "json";

    [JsonPropertyName("indented")]
    public bool Indented { get; init; } = true;
}

public sealed class CompilationConfig
{
    [JsonPropertyName("autoCheckAfterEdit")]
    public bool AutoCheckAfterEdit { get; init; } = true;

    [JsonPropertyName("severityThreshold")]
    public string SeverityThreshold { get; init; } = "Warning";
}

public sealed class DecompilerConfig
{
    [JsonPropertyName("assemblySearchPaths")]
    public IReadOnlyList<string> AssemblySearchPaths { get; init; } = [];

    [JsonPropertyName("includePrivateMembers")]
    public bool IncludePrivateMembers { get; init; } = false;
}

public sealed class McpConfig
{
    [JsonPropertyName("enabled")]
    public bool Enabled { get; init; } = false;

    [JsonPropertyName("port")]
    public int Port { get; init; } = 5050;
}
