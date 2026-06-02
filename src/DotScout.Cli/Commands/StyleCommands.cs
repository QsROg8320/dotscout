using ConsoleAppFramework;
using DotScout.Application.Commands.Style;
using DotScout.Application.Queries.Style;
using DotScout.Cli.Output;
using DotScout.Cli.Server;
using DotScout.Domain.Enums;
using LiteBus.Commands.Abstractions;
using LiteBus.Queries.Abstractions;
using System.Diagnostics;
using System.Linq;

namespace DotScout.Cli.Commands;

public class StyleCommands(
    IQueryMediator queryMediator,
    ICommandMediator commandMediator,
    JsonOutputFormatter output,
    ServerProxy? proxy = null)
{
    private async Task<bool> TryForwardAsync<T>(string cmd, T args, CancellationToken ct)
        => proxy != null && await proxy.TrySendAsync(cmd, args, output, ct);

    /// <summary>Check code style violations.</summary>
    /// <param name="file">Check single file (omit to check whole project).</param>
    /// <param name="severity">Minimum severity (default: Warning).</param>
    /// <param name="limit">Max violations to return.</param>
    /// <param name="offset">Skip first N violations.</param>
    [Command("style check")]
    public async Task CheckAsync(
        string? file = null,
        DiagnosticSeverity severity = DiagnosticSeverity.Warning,
        int limit = 50,
        int offset = 0,
        CancellationToken ct = default)
    {
        var query = new CheckStyleQuery(file, severity, offset, limit);
        if (await TryForwardAsync("style-check", query, ct)) return;
        var sw = Stopwatch.StartNew();
        try
        {
            var result = await queryMediator.QueryAsync(query, cancellationToken: ct);
            sw.Stop();
            if (result.IsSuccess)
            {
                var warnings = result.Value.QueryWarnings?
                    .Select(w => new WarningDto(w.Code, w.Message, w.Hint, w.InstallCommand, w.LearnMore))
                    .ToList();
                output.Write(ResponseEnvelopeFactory.Success("style check", result.Value, sw.ElapsedMilliseconds, warnings));
            }
            else
            {
                output.Write(ResponseEnvelopeFactory.Failure("style check", result.Errors, sw.ElapsedMilliseconds));
            }
        }
        catch (Exception ex) { sw.Stop(); output.Write(ResponseEnvelopeFactory.Exception("style check", ex, sw.ElapsedMilliseconds)); }
    }

    /// <summary>Fix code style violations (Roslyn formatting).</summary>
    /// <param name="file">Path to the file to format.</param>
    /// <param name="dryRun">Show diff without writing changes.</param>
    [Command("style fix")]
    public async Task FixAsync(
        string file,
        bool dryRun = false,
        CancellationToken ct = default)
    {
        var cmd = new FixStyleCommand(file, dryRun);
        if (await TryForwardAsync("style-fix", cmd, ct)) return;
        var sw = Stopwatch.StartNew();
        try
        {
            var result = await commandMediator.SendAsync(cmd, ct);
            sw.Stop();
            output.Write(result.IsSuccess
                ? ResponseEnvelopeFactory.Success("style fix", result.Value, sw.ElapsedMilliseconds)
                : ResponseEnvelopeFactory.Failure("style fix", result.Errors, sw.ElapsedMilliseconds));
        }
        catch (Exception ex) { sw.Stop(); output.Write(ResponseEnvelopeFactory.Exception("style fix", ex, sw.ElapsedMilliseconds)); }
    }

    /// <summary>Show active code style rules from .editorconfig.</summary>
    /// <param name="file">File to resolve .editorconfig for.</param>
    [Command("style show")]
    public async Task ShowAsync(
        string file,
        CancellationToken ct = default)
    {
        var query = new ShowStyleQuery(file);
        if (await TryForwardAsync("style-show", query, ct)) return;
        var sw = Stopwatch.StartNew();
        try
        {
            var result = await queryMediator.QueryAsync(query, cancellationToken: ct);
            sw.Stop();
            output.Write(result.IsSuccess
                ? ResponseEnvelopeFactory.Success("style show", result.Value, sw.ElapsedMilliseconds)
                : ResponseEnvelopeFactory.Failure("style show", result.Errors, sw.ElapsedMilliseconds));
        }
        catch (Exception ex) { sw.Stop(); output.Write(ResponseEnvelopeFactory.Exception("style show", ex, sw.ElapsedMilliseconds)); }
    }
}
