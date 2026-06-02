using ConsoleAppFramework;
using DotScout.Application;
using DotScout.Cli.Commands;
using DotScout.Cli.Configuration;
using DotScout.Cli.Mcp;
using DotScout.Cli.Output;
using DotScout.Cli.Server;
using DotScout.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Server;

// MUST be the very first executable statement — before any Roslyn types are loaded
try
{
    DotScout.Infrastructure.MsBuildRegistration.Register();
}
catch (Exception)
{
    var error = new
    {
        ok = false,
        command = "startup",
        data = (object?)null,
        errors = new[]
        {
            new
            {
                code = "MSBUILD_NOT_FOUND",
                message = "MSBuild not found. An installed .NET SDK is required.",
                hint = "Install the .NET SDK:",
                installCommand = "winget install Microsoft.DotNet.SDK.9",
                learnMore = "https://dot.net/download"
            }
        },
        warnings = Array.Empty<object>(),
        durationMs = 0
    };
    Console.WriteLine(System.Text.Json.JsonSerializer.Serialize(error,
        new System.Text.Json.JsonSerializerOptions { WriteIndented = true, PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase }));
    return;
}

var isMcp        = args.Contains("--mcp");
var isServer     = args.Length > 0 && args[0] == "server" && args.Contains("--pipe");
var isServerMgmt = args.Length > 0 && args[0] == "server" && !args.Contains("--pipe");
var plain        = args.Contains("--plain");
var noCache    = args.Contains("--no-cache");
var noServer   = args.Contains("--no-server") || noCache;

// Extract --config <path> flag
string? configPath = null;
var configIdx = Array.IndexOf(args, "--config");
if (configIdx >= 0 && configIdx + 1 < args.Length)
    configPath = args[configIdx + 1];

CliConfig config;
try
{
    config = ConfigLoader.Load(configPath: configPath);
}
catch (AmbiguousProjectException ape)
{
    var error = new
    {
        ok = false,
        command = "startup",
        data = (object?)null,
        errors = new[]
        {
            new
            {
                code = "AMBIGUOUS_PROJECT",
                message = ape.Message,
                hint = "Create a config: dotscout config init --project <path>",
                candidates = ape.Candidates
            }
        },
        warnings = Array.Empty<object>(),
        durationMs = 0
    };
    Console.WriteLine(System.Text.Json.JsonSerializer.Serialize(error,
        new System.Text.Json.JsonSerializerOptions { WriteIndented = true, PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase }));
    return;
}
catch (FileNotFoundException fnfe)
{
    var error = new
    {
        ok = false,
        command = "startup",
        data = (object?)null,
        errors = new[]
        {
            new
            {
                code = "CONFIG_NOT_FOUND",
                message = fnfe.Message
            }
        },
        warnings = Array.Empty<object>(),
        durationMs = 0
    };
    Console.WriteLine(System.Text.Json.JsonSerializer.Serialize(error,
        new System.Text.Json.JsonSerializerOptions { WriteIndented = true, PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase }));
    return;
}

if (isServer)
{
    var pipeName = args.SkipWhile(a => a != "--pipe").Skip(1).FirstOrDefault()
                   ?? (config.ResolvedTargetPath != null ? PipeNames.Get(config.ResolvedTargetPath) : "dotscout-default");

    var builder = Host.CreateApplicationBuilder(
        args.Where(a => a != "server").ToArray());
    builder.Logging.ClearProviders(); // server runs silently in background

    builder.Services.AddSingleton(config);
    builder.Services.AddApplication();
    builder.Services.AddInfrastructure(config.CacheDir);
    builder.Services.AddSingleton(new JsonOutputFormatter(plain: false));
    builder.Services.AddSingleton<DotScoutServer>();

    var host = builder.Build();
    var wp = host.Services.GetRequiredService<DotScout.Domain.Ports.IWorkspaceProvider>();
    if (config.ResolvedTargetPath != null)
        wp.Configure(config.ResolvedTargetPath, config.SolutionFile != null);

    // Warm up workspace in background immediately
    _ = Task.Run(() => wp.EnsureLoadedAsync(CancellationToken.None));

    var server = host.Services.GetRequiredService<DotScoutServer>();
    await server.RunAsync(pipeName, CancellationToken.None);
    return;
}

if (isMcp)
{
    var cleanArgs = args.Where(a => a != "--mcp" && a != "--no-cache").ToArray();

    var builder = Host.CreateApplicationBuilder(cleanArgs);
    builder.Logging.AddConsole(o => o.LogToStandardErrorThreshold = LogLevel.Warning);

    builder.Services.AddSingleton(config);
    builder.Services.AddApplication();
    builder.Services.AddInfrastructure(config.CacheDir);
    builder.Services
        .AddMcpServer()
        .WithStdioServerTransport()
        .WithTools<McpTools>();

    var host = builder.Build();

    var wp = host.Services.GetRequiredService<DotScout.Domain.Ports.IWorkspaceProvider>();
    if (config.ResolvedTargetPath != null)
        wp.Configure(config.ResolvedTargetPath, config.SolutionFile != null);
    if (noCache)
        await wp.InvalidateAsync();

    await host.RunAsync();
    return;
}

// CLI mode — strip --plain, --no-cache, --no-server, and --config <value>
var cliArgs = args
    .Where(a => a != "--plain" && a != "--no-cache" && a != "--no-server")
    .Where((a, i) =>
    {
        if (a == "--config") return false;
        if (i > 0 && args[i - 1] == "--config") return false;
        return true;
    })
    .ToArray();

// Set up server proxy unless --no-cache / --no-server was requested, or this is a server management command
ServerProxy? proxy = null;
if (!noServer && !isServerMgmt && config.ResolvedTargetPath != null)
{
    var pipeName = PipeNames.Get(config.ResolvedTargetPath);
    proxy = new ServerProxy(pipeName, plain);
    if (!await proxy.TryConnectAsync())
    {
        var extraArgs = configPath != null
            ? ["--config", configPath]
            : Array.Empty<string>();
        try { await proxy.EnsureServerAsync(extraArgs); }
        catch
        {
            // Server failed to start — fall back to local execution
            proxy.Dispose();
            proxy = null;
        }
    }
}

var app = ConsoleApp.Create();

app.ConfigureServices(services =>
{
    services.AddSingleton(config);
    services.AddApplication();
    services.AddInfrastructure(config.CacheDir);
    services.AddSingleton(new JsonOutputFormatter(plain));
    if (proxy != null)
        services.AddSingleton(proxy);
});

app.PostConfigureServices(provider =>
{
    var workspaceProvider = provider.GetRequiredService<DotScout.Domain.Ports.IWorkspaceProvider>();
    if (config.ResolvedTargetPath != null)
        workspaceProvider.Configure(config.ResolvedTargetPath, config.SolutionFile != null);

    if (noCache)
        workspaceProvider.InvalidateAsync().GetAwaiter().GetResult();
});

app.Add<FileCommands>();
app.Add<CheckCommands>();
app.Add<SymbolCommands>();
app.Add<InspectCommands>();
app.Add<StyleCommands>();
app.Add<DecompileCommands>();
app.Add<RefactorCommands>();
app.Add<ConfigCommands>();
app.Add<ServerCommands>();

await app.RunAsync(cliArgs);
proxy?.Dispose();
