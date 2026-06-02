using ConsoleAppFramework;
using DotScout.Application.Queries.Decompile;
using DotScout.Cli.Output;
using DotScout.Cli.Server;
using LiteBus.Queries.Abstractions;
using System.Diagnostics;

namespace DotScout.Cli.Commands;

public class DecompileCommands(IQueryMediator queryMediator, JsonOutputFormatter output, ServerProxy? proxy = null)
{
    private async Task<bool> TryForwardAsync<T>(string cmd, T args, CancellationToken ct)
        => proxy != null && await proxy.TrySendAsync(cmd, args, output, ct);

    /// <summary>Decompile an external type using ILSpy.</summary>
    /// <param name="type">Fully qualified type name (e.g. System.Collections.Generic.List`1).</param>
    /// <param name="assembly">Optional path to specific assembly.</param>
    [Command("decompile type")]
    public async Task TypeAsync(
        string type,
        string? assembly = null,
        CancellationToken ct = default)
    {
        var query = new DecompileTypeQuery(type, assembly);
        if (await TryForwardAsync("decompile-type", query, ct)) return;
        var sw = Stopwatch.StartNew();
        try
        {
            var result = await queryMediator.QueryAsync(query, cancellationToken: ct);
            sw.Stop();
            output.Write(result.IsSuccess
                ? ResponseEnvelopeFactory.Success("decompile type", result.Value, sw.ElapsedMilliseconds)
                : ResponseEnvelopeFactory.Failure("decompile type", result.Errors, sw.ElapsedMilliseconds));
        }
        catch (Exception ex) { sw.Stop(); output.Write(ResponseEnvelopeFactory.Exception("decompile type", ex, sw.ElapsedMilliseconds)); }
    }

    /// <summary>List public members of an external type.</summary>
    /// <param name="type">Fully qualified type name.</param>
    /// <param name="filter">Regex filter for member names.</param>
    /// <param name="assembly">Optional path to specific assembly.</param>
    /// <param name="limit">Max members to return.</param>
    /// <param name="offset">Skip first N members.</param>
    [Command("decompile members")]
    public async Task MembersAsync(
        string type,
        string? filter = null,
        string? assembly = null,
        int limit = 100,
        int offset = 0,
        CancellationToken ct = default)
    {
        var query = new DecompileMembersQuery(type, filter, assembly, offset, limit);
        if (await TryForwardAsync("decompile-members", query, ct)) return;
        var sw = Stopwatch.StartNew();
        try
        {
            var result = await queryMediator.QueryAsync(query, cancellationToken: ct);
            sw.Stop();
            output.Write(result.IsSuccess
                ? ResponseEnvelopeFactory.Success("decompile members", result.Value, sw.ElapsedMilliseconds)
                : ResponseEnvelopeFactory.Failure("decompile members", result.Errors, sw.ElapsedMilliseconds));
        }
        catch (Exception ex) { sw.Stop(); output.Write(ResponseEnvelopeFactory.Exception("decompile members", ex, sw.ElapsedMilliseconds)); }
    }
}
