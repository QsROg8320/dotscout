using ConsoleAppFramework;
using DotScout.Application.Queries.Inspect;
using DotScout.Cli.Output;
using DotScout.Cli.Server;
using LiteBus.Queries.Abstractions;
using System.Diagnostics;
using DotScout.Application.Queries.Symbol;

namespace DotScout.Cli.Commands;

public class InspectCommands(IQueryMediator queryMediator, JsonOutputFormatter output, ServerProxy? proxy = null)
{
    private async Task<bool> TryForwardAsync<T>(string cmd, T args, CancellationToken ct)
        => proxy != null && await proxy.TrySendAsync(cmd, args, output, ct);

    /// <summary>Find all callers of a method.</summary>
    /// <param name="file">Path to the C# file containing the method.</param>
    /// <param name="line">Line number of the method.</param>
    /// <param name="symbol">Symbol name.</param>
    /// <param name="limit">Max callers to return (default 50).</param>
    /// <param name="offset">Skip first N callers.</param>
    [Command("inspect callers")]
    public async Task CallersAsync(
        string file,
        int line,
        string symbol,
        int limit = 50,
        int offset = 0,
        CancellationToken ct = default)
    {
        var query = new CallersQuery(file, line, symbol, limit, offset);
        if (await TryForwardAsync("inspect-callers", query, ct)) return;
        var sw = Stopwatch.StartNew();
        try
        {
            var result = await queryMediator.QueryAsync(query, cancellationToken: ct);
            sw.Stop();
            output.Write(result.IsSuccess
                ? ResponseEnvelopeFactory.Success("inspect callers", result.Value, sw.ElapsedMilliseconds)
                : ResponseEnvelopeFactory.Failure("inspect callers", result.Errors, sw.ElapsedMilliseconds));
        }
        catch (Exception ex) { sw.Stop(); output.Write(ResponseEnvelopeFactory.Exception("inspect callers", ex, sw.ElapsedMilliseconds)); }
    }

    /// <summary>Find all methods called by a method.</summary>
    /// <param name="file">Path to the C# file containing the method.</param>
    /// <param name="line">Line number of the method.</param>
    /// <param name="symbol">Symbol name.</param>
    /// <param name="limit">Max callees to return (default 50).</param>
    /// <param name="offset">Skip first N callees.</param>
    [Command("inspect callees")]
    public async Task CalleesAsync(
        string file,
        int line,
        string symbol,
        int limit = 50,
        int offset = 0,
        CancellationToken ct = default)
    {
        var query = new CalleesQuery(file, line, symbol, limit, offset);
        if (await TryForwardAsync("inspect-callees", query, ct)) return;
        var sw = Stopwatch.StartNew();
        try
        {
            var result = await queryMediator.QueryAsync(query, cancellationToken: ct);
            sw.Stop();
            output.Write(result.IsSuccess
                ? ResponseEnvelopeFactory.Success("inspect callees", result.Value, sw.ElapsedMilliseconds)
                : ResponseEnvelopeFactory.Failure("inspect callees", result.Errors, sw.ElapsedMilliseconds));
        }
        catch (Exception ex) { sw.Stop(); output.Write(ResponseEnvelopeFactory.Exception("inspect callees", ex, sw.ElapsedMilliseconds)); }
    }

    /// <summary>Get the full inheritance chain for a type.</summary>
    /// <param name="type">Full type name.</param>
    [Command("inspect inheritance")]
    public async Task InheritanceAsync(
        string type,
        CancellationToken ct = default)
    {
        var query = new InheritanceQuery(type);
        if (await TryForwardAsync("inspect-inheritance", query, ct)) return;
        var sw = Stopwatch.StartNew();
        try
        {
            var result = await queryMediator.QueryAsync(query, cancellationToken: ct);
            sw.Stop();
            output.Write(result.IsSuccess
                ? ResponseEnvelopeFactory.Success("inspect inheritance", result.Value, sw.ElapsedMilliseconds)
                : ResponseEnvelopeFactory.Failure("inspect inheritance", result.Errors, sw.ElapsedMilliseconds));
        }
        catch (Exception ex) { sw.Stop(); output.Write(ResponseEnvelopeFactory.Exception("inspect inheritance", ex, sw.ElapsedMilliseconds)); }
    }

    /// <summary>Find all types that implement an interface.</summary>
    /// <param name="type">Interface full type name.</param>
    /// <param name="limit">Max results to return (default 50).</param>
    /// <param name="offset">Skip first N results.</param>
    [Command("inspect implementors")]
    public async Task ImplementorsAsync(
        string type,
        int limit = 50,
        int offset = 0,
        CancellationToken ct = default)
    {
        var query = new ImplementorsQuery(type, limit, offset);
        if (await TryForwardAsync("inspect-implementors", query, ct)) return;
        var sw = Stopwatch.StartNew();
        try
        {
            var result = await queryMediator.QueryAsync(query, cancellationToken: ct);
            sw.Stop();
            output.Write(result.IsSuccess
                ? ResponseEnvelopeFactory.Success("inspect implementors", result.Value, sw.ElapsedMilliseconds)
                : ResponseEnvelopeFactory.Failure("inspect implementors", result.Errors, sw.ElapsedMilliseconds));
        }
        catch (Exception ex) { sw.Stop(); output.Write(ResponseEnvelopeFactory.Exception("inspect implementors", ex, sw.ElapsedMilliseconds)); }
    }

    /// <summary>Find all overrides of a virtual/abstract member.</summary>
    /// <param name="file">Path to the C# file containing the member.</param>
    /// <param name="line">Line number of the member.</param>
    /// <param name="symbol">Symbol name.</param>
    /// <param name="limit">Max overrides to return (default 50).</param>
    /// <param name="offset">Skip first N overrides.</param>
    [Command("inspect overrides")]
    public async Task OverridesAsync(
        string file,
        int line,
        string symbol,
        int limit = 50,
        int offset = 0,
        CancellationToken ct = default)
    {
        var query = new OverridesQuery(file, line, symbol, limit, offset);
        if (await TryForwardAsync("inspect-overrides", query, ct)) return;
        var sw = Stopwatch.StartNew();
        try
        {
            var result = await queryMediator.QueryAsync(query, cancellationToken: ct);
            sw.Stop();
            output.Write(result.IsSuccess
                ? ResponseEnvelopeFactory.Success("inspect overrides", result.Value, sw.ElapsedMilliseconds)
                : ResponseEnvelopeFactory.Failure("inspect overrides", result.Errors, sw.ElapsedMilliseconds));
        }
        catch (Exception ex) { sw.Stop(); output.Write(ResponseEnvelopeFactory.Exception("inspect overrides", ex, sw.ElapsedMilliseconds)); }
    }

    /// <summary>Find potentially dead (unreferenced) code symbols.</summary>
    /// <param name="includePublic">Include public symbols in dead code analysis.</param>
    /// <param name="limit">Max results to return (default 50).</param>
    /// <param name="offset">Skip first N results.</param>
    [Command("inspect dead-code")]
    public async Task DeadCodeAsync(
        bool includePublic = false,
        int limit = 50,
        int offset = 0,
        CancellationToken ct = default)
    {
        var query = new DeadCodeQuery(includePublic, limit, offset);
        if (await TryForwardAsync("inspect-dead-code", query, ct)) return;
        var sw = Stopwatch.StartNew();
        try
        {
            var result = await queryMediator.QueryAsync(query, cancellationToken: ct);
            sw.Stop();
            output.Write(result.IsSuccess
                ? ResponseEnvelopeFactory.Success("inspect dead-code", result.Value, sw.ElapsedMilliseconds)
                : ResponseEnvelopeFactory.Failure("inspect dead-code", result.Errors, sw.ElapsedMilliseconds));
        }
        catch (Exception ex) { sw.Stop(); output.Write(ResponseEnvelopeFactory.Exception("inspect dead-code", ex, sw.ElapsedMilliseconds)); }
    }

    /// <summary>Analyze type-level dependencies (coupling/instability).</summary>
    /// <param name="type">Fully qualified type name.</param>
    [Command("inspect dependency")]
    public async Task DependencyAsync(string type, CancellationToken ct = default)
    {
        var query = new DependencyQuery(type);
        if (await TryForwardAsync("inspect-dependency", query, ct)) return;
        var sw = Stopwatch.StartNew();
        try
        {
            var result = await queryMediator.QueryAsync(query, cancellationToken: ct);
            sw.Stop();
            output.Write(result.IsSuccess
                ? ResponseEnvelopeFactory.Success("inspect dependency", result.Value, sw.ElapsedMilliseconds)
                : ResponseEnvelopeFactory.Failure("inspect dependency", result.Errors, sw.ElapsedMilliseconds));
        }
        catch (Exception ex) { sw.Stop(); output.Write(ResponseEnvelopeFactory.Exception("inspect dependency", ex, sw.ElapsedMilliseconds)); }
    }

    /// <summary>Calculate code metrics for a file or symbol.</summary>
    /// <param name="file">Path to the C# file.</param>
    /// <param name="symbol">Symbol name for single-symbol metrics (optional).</param>
    /// <param name="limit">Max results to return when listing all symbols (default 100).</param>
    /// <param name="offset">Skip first N results.</param>
    [Command("inspect metrics")]
    public async Task MetricsAsync(
        string file,
        string? symbol = null,
        int limit = 100,
        int offset = 0,
        CancellationToken ct = default)
    {
        var query = new MetricsQuery(file, symbol, limit, offset);
        if (await TryForwardAsync("inspect-metrics", query, ct)) return;
        var sw = Stopwatch.StartNew();
        try
        {
            var result = await queryMediator.QueryAsync(query, cancellationToken: ct);
            sw.Stop();
            output.Write(result.IsSuccess
                ? ResponseEnvelopeFactory.Success("inspect metrics", result.Value, sw.ElapsedMilliseconds)
                : ResponseEnvelopeFactory.Failure("inspect metrics", result.Errors, sw.ElapsedMilliseconds));
        }
        catch (Exception ex) { sw.Stop(); output.Write(ResponseEnvelopeFactory.Exception("inspect metrics", ex, sw.ElapsedMilliseconds)); }
    }

    /// <summary>Show project metadata: target framework, packages, project references.</summary>
    /// <param name="project">Path to .csproj (optional, uses configured project if omitted).</param>
    [Command("inspect project-info")]
    public async Task ProjectInfoAsync(
        string? project = null,
        CancellationToken ct = default)
    {
        var query = new ProjectInfoQuery(project);
        if (await TryForwardAsync("inspect-project-info", query, ct)) return;
        var sw = Stopwatch.StartNew();
        try
        {
            var result = await queryMediator.QueryAsync(query, cancellationToken: ct);
            sw.Stop();
            output.Write(result.IsSuccess
                ? ResponseEnvelopeFactory.Success("inspect project-info", result.Value, sw.ElapsedMilliseconds)
                : ResponseEnvelopeFactory.Failure("inspect project-info", result.Errors, sw.ElapsedMilliseconds));
        }
        catch (Exception ex) { sw.Stop(); output.Write(ResponseEnvelopeFactory.Exception("inspect project-info", ex, sw.ElapsedMilliseconds)); }
    }

    /// <summary>Show solution structure: projects and their source files.</summary>
    [Command("inspect solution-structure")]
    public async Task SolutionStructureAsync(CancellationToken ct = default)
    {
        var query = new SolutionStructureQuery();
        if (await TryForwardAsync("inspect-solution-structure", query, ct)) return;
        var sw = Stopwatch.StartNew();
        try
        {
            var result = await queryMediator.QueryAsync(query, cancellationToken: ct);
            sw.Stop();
            output.Write(result.IsSuccess
                ? ResponseEnvelopeFactory.Success("inspect solution-structure", result.Value, sw.ElapsedMilliseconds)
                : ResponseEnvelopeFactory.Failure("inspect solution-structure", result.Errors, sw.ElapsedMilliseconds));
        }
        catch (Exception ex) { sw.Stop(); output.Write(ResponseEnvelopeFactory.Exception("inspect solution-structure", ex, sw.ElapsedMilliseconds)); }
    }
}
