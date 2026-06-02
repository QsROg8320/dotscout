using ConsoleAppFramework;
using DotScout.Cli.Configuration;
using DotScout.Cli.Output;
using System.Diagnostics;
using System.Text.Json;

namespace DotScout.Cli.Commands;

public class ConfigCommands(CliConfig config, JsonOutputFormatter output)
{
    /// <summary>Show current configuration and discovered project.</summary>
    [Command("config show")]
    public void Show()
    {
        var sw = Stopwatch.StartNew();
        var data = new
        {
            projectRoot = config.ProjectRoot,
            resolvedTarget = config.ResolvedTargetPath,
            solutionFile = config.SolutionFile,
            projectFile = config.ProjectFile,
            cacheDir = config.CacheDir,
            autoCheckAfterEdit = config.Compilation.AutoCheckAfterEdit,
            severityThreshold = config.Compilation.SeverityThreshold
        };
        output.Write(ResponseEnvelopeFactory.Success("config show", data, sw.ElapsedMilliseconds));
    }

    /// <summary>Create a dotscout.json config file in the current directory.</summary>
    /// <param name="project">Path to .csproj file.</param>
    /// <param name="solution">Path to .sln file.</param>
    [Command("config init")]
    public async Task InitAsync(
        string? project = null,
        string? solution = null,
        CancellationToken ct = default)
    {
        var sw = Stopwatch.StartNew();
        var configPath = Path.Combine(Directory.GetCurrentDirectory(), "dotscout.json");

        if (File.Exists(configPath))
        {
            output.Write(ResponseEnvelopeFactory.Failure("config init",
                [new FluentResults.Error($"dotscout.json already exists at {configPath}. Delete it first.")],
                sw.ElapsedMilliseconds));
            return;
        }

        var configContent = new
        {
            projectFile = project,
            solutionFile = solution,
            msbuildPath = (string?)null,
            cacheDir = ".dotscout/cache",
            output = new { format = "json", indented = true },
            compilation = new { autoCheckAfterEdit = true, severityThreshold = "Warning" },
            decompiler = new { assemblySearchPaths = Array.Empty<string>(), includePrivateMembers = false }
        };

        var json = JsonSerializer.Serialize(configContent, new JsonSerializerOptions { WriteIndented = true });
        await File.WriteAllTextAsync(configPath, json, ct);

        output.Write(ResponseEnvelopeFactory.Success("config init",
            new { configFile = configPath, projectFile = project, solutionFile = solution },
            sw.ElapsedMilliseconds));
    }
}
