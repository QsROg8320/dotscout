using ConsoleAppFramework;
using DotScout.Application.Queries.Check;
using DotScout.Cli.Output;
using DotScout.Cli.Server;
using DotScout.Domain.Enums;
using LiteBus.Queries.Abstractions;
using System.Diagnostics;

namespace DotScout.Cli.Commands;

public class CheckCommands(IQueryMediator queryMediator, JsonOutputFormatter output, ServerProxy? proxy = null)
{
    /// <summary>Run Roslyn compile check and report diagnostics.</summary>
    /// <param name="file">Check single file only (optional; omit to check whole project).</param>
    /// <param name="severity">Minimum diagnostic severity to report (default: Warning).</param>
    /// <param name="limit">Max diagnostics to return (default 50).</param>
    /// <param name="offset">Skip first N diagnostics.</param>
    [Command("check compile")]
    public async Task CompileAsync(
        string? file = null,
        DiagnosticSeverity severity = DiagnosticSeverity.Warning,
        int limit = 50,
        int offset = 0,
        CancellationToken ct = default)
    {
        var query = new CompileCheckQuery(file, severity, offset, limit);
        if (proxy != null && await proxy.TrySendAsync("check-compile", query, output, ct)) return;
        var sw = Stopwatch.StartNew();
        try
        {
            var result = await queryMediator.QueryAsync(query, cancellationToken: ct);
            sw.Stop();
            output.Write(result.IsSuccess
                ? ResponseEnvelopeFactory.Success("check compile", result.Value, sw.ElapsedMilliseconds)
                : ResponseEnvelopeFactory.Failure("check compile", result.Errors, sw.ElapsedMilliseconds));
        }
        catch (Exception ex) { sw.Stop(); output.Write(ResponseEnvelopeFactory.Exception("check compile", ex, sw.ElapsedMilliseconds)); }
    }
}
