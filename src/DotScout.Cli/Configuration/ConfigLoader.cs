using System.Text.Json;

namespace DotScout.Cli.Configuration;

public static class ConfigLoader
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip
    };

    public static CliConfig Load(string? explicitProject = null, string? explicitSolution = null, string? configPath = null)
    {
        // 0. Explicit --config file takes highest priority
        if (!string.IsNullOrWhiteSpace(configPath))
        {
            if (!File.Exists(configPath))
                throw new FileNotFoundException($"Config file not found: {configPath}", configPath);
            var json = File.ReadAllText(configPath);
            var cfg = JsonSerializer.Deserialize<CliConfig>(json, JsonOptions) ?? new CliConfig();
            var root = Path.GetDirectoryName(Path.GetFullPath(configPath))!;
            cfg.ProjectRoot = root;
            cfg.ResolvedTargetPath = cfg.SolutionFile != null
                ? Path.GetFullPath(Path.Combine(root, cfg.SolutionFile))
                : cfg.ProjectFile != null
                    ? Path.GetFullPath(Path.Combine(root, cfg.ProjectFile))
                    : null;
            return cfg;
        }

        // 1. Explicit override via CLI flags
        if (!string.IsNullOrWhiteSpace(explicitSolution))
            return CreateFromExplicit(explicitSolution, isSolution: true);
        if (!string.IsNullOrWhiteSpace(explicitProject))
            return CreateFromExplicit(explicitProject, isSolution: false);

        // 2. Walk up looking for dotscout.json
        var configFile = WalkUp(Directory.GetCurrentDirectory(), "dotscout.json");
        if (configFile != null)
        {
            var json = File.ReadAllText(configFile);
            var config = JsonSerializer.Deserialize<CliConfig>(json, JsonOptions) ?? new CliConfig();
            var root = Path.GetDirectoryName(configFile)!;
            var target = config.SolutionFile != null
                ? Path.GetFullPath(Path.Combine(root, config.SolutionFile))
                : config.ProjectFile != null
                    ? Path.GetFullPath(Path.Combine(root, config.ProjectFile))
                    : null;
            config.ProjectRoot = root;
            config.ResolvedTargetPath = target;
            return config;
        }

        // 3. Auto-discover .sln
        var sln = WalkUp(Directory.GetCurrentDirectory(), "*.sln", glob: true);
        if (sln != null)
            return CreateFromExplicit(sln, isSolution: true);

        // 4. Auto-discover .csproj — error if ambiguous
        var csproj = DiscoverCsproj(Directory.GetCurrentDirectory());
        if (csproj != null)
            return CreateFromExplicit(csproj, isSolution: false);

        // 5. Return empty config — commands will return PROJECT_NOT_FOUND
        return new CliConfig { ProjectRoot = Directory.GetCurrentDirectory() };
    }

    private static CliConfig CreateFromExplicit(string path, bool isSolution)
    {
        var abs = Path.GetFullPath(path);
        var root = Path.GetDirectoryName(abs) ?? Directory.GetCurrentDirectory();
        return new CliConfig
        {
            SolutionFile = isSolution ? path : null,
            ProjectFile  = isSolution ? null  : path,
            ProjectRoot  = root,
            ResolvedTargetPath = abs
        };
    }

    private static string? WalkUp(string start, string fileName, bool glob = false)
    {
        var dir = new DirectoryInfo(start);
        while (dir != null)
        {
            if (glob)
            {
                var match = dir.GetFiles(fileName).FirstOrDefault();
                if (match != null) return match.FullName;
            }
            else
            {
                var candidate = Path.Combine(dir.FullName, fileName);
                if (File.Exists(candidate)) return candidate;
            }
            dir = dir.Parent;
        }
        return null;
    }

    private static string? DiscoverCsproj(string start)
    {
        var dir = new DirectoryInfo(start);
        while (dir != null)
        {
            var projs = dir.GetFiles("*.csproj");
            if (projs.Length == 1) return projs[0].FullName;
            if (projs.Length > 1)
                throw new AmbiguousProjectException(
                    projs.Select(p => p.FullName).ToArray());
            dir = dir.Parent;
        }
        return null;
    }
}

public sealed class AmbiguousProjectException : Exception
{
    public string[] Candidates { get; }
    public AmbiguousProjectException(string[] candidates)
        : base("Multiple .csproj files found. Use --project or create dotscout.json.")
        => Candidates = candidates;
}
