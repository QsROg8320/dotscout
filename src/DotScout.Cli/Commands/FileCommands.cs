using ConsoleAppFramework;
using DotScout.Application.Commands.File;
using DotScout.Application.Queries.File;
using DotScout.Cli.Output;
using DotScout.Cli.Server;
using LiteBus.Commands.Abstractions;
using LiteBus.Queries.Abstractions;
using System.Diagnostics;

namespace DotScout.Cli.Commands;

public class FileCommands(
    IQueryMediator queryMediator,
    ICommandMediator commandMediator,
    JsonOutputFormatter output,
    ServerProxy? proxy = null)
{
    private async Task<bool> TryForwardAsync<T>(string cmd, T args, CancellationToken ct)
        => proxy != null && await proxy.TrySendAsync(cmd, args, output, ct);

    /// <summary>Read file content with line numbers.</summary>
    /// <param name="file">Path to the C# file (relative to project root).</param>
    /// <param name="from">Start line, 1-based.</param>
    /// <param name="to">End line, 1-based inclusive.</param>
    /// <param name="page">Page number (alternative to from/to, 1-based).</param>
    /// <param name="pageSize">Lines per page when using --page (default 50).</param>
    [Command("file read")]
    public async Task ReadAsync(
        string file,
        int? from = null,
        int? to = null,
        int? page = null,
        int? pageSize = null,
        CancellationToken ct = default)
    {
        var query = new ReadFileQuery(file, from, to, page, pageSize);
        if (await TryForwardAsync("file-read", query, ct)) return;
        var sw = Stopwatch.StartNew();
        try
        {
            var result = await queryMediator.QueryAsync(query, cancellationToken: ct);
            sw.Stop();
            output.Write(result.IsSuccess
                ? ResponseEnvelopeFactory.Success("file read", result.Value, sw.ElapsedMilliseconds)
                : ResponseEnvelopeFactory.Failure("file read", result.Errors, sw.ElapsedMilliseconds));
        }
        catch (Exception ex) { sw.Stop(); output.Write(ResponseEnvelopeFactory.Exception("file read", ex, sw.ElapsedMilliseconds)); }
    }

    /// <summary>List C# files in a directory.</summary>
    /// <param name="dir">Root directory to list (default: current directory).</param>
    /// <param name="pattern">Glob pattern (default **/*.cs).</param>
    /// <param name="limit">Max files to return (default 100).</param>
    /// <param name="offset">Skip first N files.</param>
    [Command("file list")]
    public async Task ListAsync(
        string? dir = null,
        string? pattern = null,
        int limit = 100,
        int offset = 0,
        CancellationToken ct = default)
    {
        var root = string.IsNullOrWhiteSpace(dir) ? Directory.GetCurrentDirectory() : dir;
        var query = new ListFilesQuery(root, pattern, offset, limit);
        if (await TryForwardAsync("file-list", query, ct)) return;
        var sw = Stopwatch.StartNew();
        try
        {
            var result = await queryMediator.QueryAsync(query, cancellationToken: ct);
            sw.Stop();
            output.Write(result.IsSuccess
                ? ResponseEnvelopeFactory.Success("file list", result.Value, sw.ElapsedMilliseconds)
                : ResponseEnvelopeFactory.Failure("file list", result.Errors, sw.ElapsedMilliseconds));
        }
        catch (Exception ex) { sw.Stop(); output.Write(ResponseEnvelopeFactory.Exception("file list", ex, sw.ElapsedMilliseconds)); }
    }

    /// <summary>Search text or regex pattern across C# files.</summary>
    /// <param name="pattern">Text or regex pattern to search for.</param>
    /// <param name="dir">Root directory to search (default: current directory).</param>
    /// <param name="regex">-r, Treat pattern as regular expression.</param>
    /// <param name="fileGlob">File glob filter (default **/*.cs).</param>
    /// <param name="limit">Max matches to return (default 50).</param>
    /// <param name="offset">Skip first N matches.</param>
    [Command("file search")]
    public async Task SearchAsync(
        string pattern,
        string? dir = null,
        bool regex = false,
        string? fileGlob = null,
        int limit = 50,
        int offset = 0,
        CancellationToken ct = default)
    {
        var root = string.IsNullOrWhiteSpace(dir) ? Directory.GetCurrentDirectory() : dir;
        var query = new SearchFilesQuery(root, pattern, regex, fileGlob, offset, limit);
        if (await TryForwardAsync("file-search", query, ct)) return;
        var sw = Stopwatch.StartNew();
        try
        {
            var result = await queryMediator.QueryAsync(query, cancellationToken: ct);
            sw.Stop();
            output.Write(result.IsSuccess
                ? ResponseEnvelopeFactory.Success("file search", result.Value, sw.ElapsedMilliseconds)
                : ResponseEnvelopeFactory.Failure("file search", result.Errors, sw.ElapsedMilliseconds));
        }
        catch (Exception ex) { sw.Stop(); output.Write(ResponseEnvelopeFactory.Exception("file search", ex, sw.ElapsedMilliseconds)); }
    }

    /// <summary>Apply Roslyn formatting to a C# file.</summary>
    /// <param name="file">Path to the C# file.</param>
    [Command("file format")]
    public async Task FormatAsync(string file, CancellationToken ct = default)
    {
        var cmd = new FormatFileCommand(file);
        if (await TryForwardAsync("file-format", cmd, ct)) return;
        var sw = Stopwatch.StartNew();
        try
        {
            var result = await commandMediator.SendAsync(cmd, ct);
            sw.Stop();
            output.Write(result.IsSuccess
                ? ResponseEnvelopeFactory.Success("file format", result.Value, sw.ElapsedMilliseconds)
                : ResponseEnvelopeFactory.Failure("file format", result.Errors, sw.ElapsedMilliseconds));
        }
        catch (Exception ex) { sw.Stop(); output.Write(ResponseEnvelopeFactory.Exception("file format", ex, sw.ElapsedMilliseconds)); }
    }
}
