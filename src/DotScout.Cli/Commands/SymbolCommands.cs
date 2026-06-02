using ConsoleAppFramework;
using DotScout.Application.Commands.Symbol;
using DotScout.Application.Queries.Symbol;
using DotScout.Cli.Output;
using DotScout.Cli.Server;
using LiteBus.Commands.Abstractions;
using LiteBus.Queries.Abstractions;
using System.Diagnostics;
using DotScout.Application.Commands.Refactor;

namespace DotScout.Cli.Commands;

public class SymbolCommands(
    IQueryMediator queryMediator,
    ICommandMediator commandMediator,
    JsonOutputFormatter output,
    ServerProxy? proxy = null)
{
    private async Task<bool> TryForwardAsync<T>(string cmd, T args, CancellationToken ct)
        => proxy != null && await proxy.TrySendAsync(cmd, args, output, ct);

    /// <summary>List all symbols in a file.</summary>
    /// <param name="file">Path to the C# file.</param>
    /// <param name="kind">Filter by symbol kind (Class, Interface, Method, etc.).</param>
    /// <param name="includeMembers">Include member symbols.</param>
    /// <param name="limit">Max symbols to return (default 100).</param>
    /// <param name="offset">Skip first N symbols.</param>
    [Command("symbol list")]
    public async Task ListAsync(
        string file,
        string? kind = null,
        bool includeMembers = false,
        int limit = 100,
        int offset = 0,
        CancellationToken ct = default)
    {
        var query = new ListSymbolsQuery(file, kind, includeMembers, limit, offset);
        if (await TryForwardAsync("symbol-list", query, ct)) return;
        var sw = Stopwatch.StartNew();
        try
        {
            var result = await queryMediator.QueryAsync(query, cancellationToken: ct);
            sw.Stop();
            output.Write(result.IsSuccess
                ? ResponseEnvelopeFactory.Success("symbol list", result.Value, sw.ElapsedMilliseconds)
                : ResponseEnvelopeFactory.Failure("symbol list", result.Errors, sw.ElapsedMilliseconds));
        }
        catch (Exception ex) { sw.Stop(); output.Write(ResponseEnvelopeFactory.Exception("symbol list", ex, sw.ElapsedMilliseconds)); }
    }

    /// <summary>Get full source text of a named symbol.</summary>
    /// <param name="file">Path to the C# file.</param>
    /// <param name="symbol">Symbol name to read.</param>
    /// <param name="line">Line number for disambiguation.</param>
    [Command("symbol read")]
    public async Task ReadAsync(
        string file,
        string symbol,
        int? line = null,
        CancellationToken ct = default)
    {
        var query = new ReadSymbolQuery(file, symbol, line);
        if (await TryForwardAsync("symbol-read", query, ct)) return;
        var sw = Stopwatch.StartNew();
        try
        {
            var result = await queryMediator.QueryAsync(query, cancellationToken: ct);
            sw.Stop();
            output.Write(result.IsSuccess
                ? ResponseEnvelopeFactory.Success("symbol read", result.Value, sw.ElapsedMilliseconds)
                : ResponseEnvelopeFactory.Failure("symbol read", result.Errors, sw.ElapsedMilliseconds));
        }
        catch (Exception ex) { sw.Stop(); output.Write(ResponseEnvelopeFactory.Exception("symbol read", ex, sw.ElapsedMilliseconds)); }
    }

    /// <summary>Find all references to a symbol.</summary>
    /// <param name="file">Path to the C# file containing the symbol.</param>
    /// <param name="line">Line number of the symbol.</param>
    /// <param name="symbol">Symbol name.</param>
    /// <param name="limit">Max usages to return (default 50).</param>
    /// <param name="offset">Skip first N usages.</param>
    [Command("symbol find-usages")]
    public async Task FindUsagesAsync(
        string file,
        int line,
        string symbol,
        int limit = 50,
        int offset = 0,
        CancellationToken ct = default)
    {
        var query = new FindUsagesQuery(file, line, symbol, limit, offset);
        if (await TryForwardAsync("symbol-find-usages", query, ct)) return;
        var sw = Stopwatch.StartNew();
        try
        {
            var result = await queryMediator.QueryAsync(query, cancellationToken: ct);
            sw.Stop();
            output.Write(result.IsSuccess
                ? ResponseEnvelopeFactory.Success("symbol find-usages", result.Value, sw.ElapsedMilliseconds)
                : ResponseEnvelopeFactory.Failure("symbol find-usages", result.Errors, sw.ElapsedMilliseconds));
        }
        catch (Exception ex) { sw.Stop(); output.Write(ResponseEnvelopeFactory.Exception("symbol find-usages", ex, sw.ElapsedMilliseconds)); }
    }

    /// <summary>Get the full type of a variable at a line.</summary>
    /// <param name="file">Path to the C# file.</param>
    /// <param name="line">Line number of the variable.</param>
    /// <param name="variable">Variable name to resolve.</param>
    [Command("symbol resolve-type")]
    public async Task ResolveTypeAsync(
        string file,
        int line,
        string variable,
        CancellationToken ct = default)
    {
        var query = new ResolveTypeQuery(file, line, variable);
        if (await TryForwardAsync("symbol-resolve-type", query, ct)) return;
        var sw = Stopwatch.StartNew();
        try
        {
            var result = await queryMediator.QueryAsync(query, cancellationToken: ct);
            sw.Stop();
            output.Write(result.IsSuccess
                ? ResponseEnvelopeFactory.Success("symbol resolve-type", result.Value, sw.ElapsedMilliseconds)
                : ResponseEnvelopeFactory.Failure("symbol resolve-type", result.Errors, sw.ElapsedMilliseconds));
        }
        catch (Exception ex) { sw.Stop(); output.Write(ResponseEnvelopeFactory.Exception("symbol resolve-type", ex, sw.ElapsedMilliseconds)); }
    }

    /// <summary>Go to where a symbol is defined.</summary>
    /// <param name="file">Path to the C# file.</param>
    /// <param name="line">Line number of the symbol.</param>
    /// <param name="symbol">Symbol name.</param>
    [Command("symbol goto-definition")]
    public async Task GotoDefinitionAsync(
        string file,
        int line,
        string symbol,
        CancellationToken ct = default)
    {
        var query = new GotoDefinitionQuery(file, line, symbol);
        if (await TryForwardAsync("symbol-goto-definition", query, ct)) return;
        var sw = Stopwatch.StartNew();
        try
        {
            var result = await queryMediator.QueryAsync(query, cancellationToken: ct);
            sw.Stop();
            output.Write(result.IsSuccess
                ? ResponseEnvelopeFactory.Success("symbol goto-definition", result.Value, sw.ElapsedMilliseconds)
                : ResponseEnvelopeFactory.Failure("symbol goto-definition", result.Errors, sw.ElapsedMilliseconds));
        }
        catch (Exception ex) { sw.Stop(); output.Write(ResponseEnvelopeFactory.Exception("symbol goto-definition", ex, sw.ElapsedMilliseconds)); }
    }

    /// <summary>Search symbols by name pattern across the project.</summary>
    /// <param name="pattern">Name pattern to search for.</param>
    /// <param name="kind">Filter by symbol kind (Class, Interface, Method, Type, etc.).</param>
    /// <param name="regex">-r, Treat pattern as regular expression.</param>
    /// <param name="limit">Max results to return (default 50).</param>
    /// <param name="offset">Skip first N results.</param>
    /// <param name="includePackages">Also search NuGet package assemblies referenced by the project.</param>
    [Command("symbol search")]
    public async Task SearchAsync(
        string pattern,
        string? kind = null,
        bool regex = false,
        int limit = 50,
        int offset = 0,
        bool includePackages = false,
        CancellationToken ct = default)
    {
        var query = new SearchSymbolsQuery(pattern, kind, regex, limit, offset, includePackages);
        if (await TryForwardAsync("symbol-search", query, ct)) return;
        var sw = Stopwatch.StartNew();
        try
        {
            var result = await queryMediator.QueryAsync(query, cancellationToken: ct);
            sw.Stop();
            output.Write(result.IsSuccess
                ? ResponseEnvelopeFactory.Success("symbol search", result.Value, sw.ElapsedMilliseconds)
                : ResponseEnvelopeFactory.Failure("symbol search", result.Errors, sw.ElapsedMilliseconds));
        }
        catch (Exception ex) { sw.Stop(); output.Write(ResponseEnvelopeFactory.Exception("symbol search", ex, sw.ElapsedMilliseconds)); }
    }

    /// <summary>Get full info about a symbol at cursor position.</summary>
    /// <param name="file">Path to the C# file.</param>
    /// <param name="line">Line number of the symbol.</param>
    /// <param name="symbol">Symbol name.</param>
    [Command("symbol hover")]
    public async Task HoverAsync(
        string file,
        int line,
        string symbol,
        CancellationToken ct = default)
    {
        var query = new HoverQuery(file, line, symbol);
        if (await TryForwardAsync("symbol-hover", query, ct)) return;
        var sw = Stopwatch.StartNew();
        try
        {
            var result = await queryMediator.QueryAsync(query, cancellationToken: ct);
            sw.Stop();
            output.Write(result.IsSuccess
                ? ResponseEnvelopeFactory.Success("symbol hover", result.Value, sw.ElapsedMilliseconds)
                : ResponseEnvelopeFactory.Failure("symbol hover", result.Errors, sw.ElapsedMilliseconds));
        }
        catch (Exception ex) { sw.Stop(); output.Write(ResponseEnvelopeFactory.Exception("symbol hover", ex, sw.ElapsedMilliseconds)); }
    }

    /// <summary>Replace a symbol's (method/property) implementation.</summary>
    /// <param name="file">Path to the C# file.</param>
    /// <param name="symbol">Name of the symbol to edit.</param>
    /// <param name="contentFile">-f, Path to file containing new implementation (use - for stdin).</param>
    /// <param name="content">Inline new implementation (alternative to --content-file).</param>
    /// <param name="line">Line number to disambiguate overloads.</param>
    /// <param name="dryRun">Show diff without writing to disk.</param>
    /// <param name="noCheck">Skip compile check after edit.</param>
    /// <param name="replaceTrivia">Replace original attributes and XML-doc (default: keep originals).</param>
    [Command("symbol edit")]
    public async Task EditAsync(
        string file,
        string symbol,
        string? contentFile = null,
        string? content = null,
        int? line = null,
        bool dryRun = false,
        bool noCheck = false,
        bool replaceTrivia = false,
        CancellationToken ct = default)
    {
        var sw = Stopwatch.StartNew();
        try
        {
            // Resolve content from file, stdin, or inline.
            // Unescape \n, \t, \\ when coming from --content (CLI passes literal backslash-n).
            // File and stdin are read as-is (already contain real newlines).
            string? resolvedContent = content != null
                ? ContentHelper.UnescapeContent(content)
                : null;
            if (resolvedContent is null && contentFile != null)
            {
                resolvedContent = contentFile == "-"
                    ? await Console.In.ReadToEndAsync(ct)
                    : await File.ReadAllTextAsync(contentFile, ct);
            }

            if (string.IsNullOrWhiteSpace(resolvedContent))
            {
                output.Write(ResponseEnvelopeFactory.Failure("symbol edit",
                    [new FluentResults.Error("Content is required. Use --content or --content-file.")],
                    sw.ElapsedMilliseconds));
                return;
            }

            var editCmd = new EditSymbolCommand(file, symbol, line, resolvedContent, dryRun, KeepTrivia: !replaceTrivia);
            if (await TryForwardAsync("symbol-edit", editCmd, ct)) return;

            var result = await commandMediator.SendAsync(editCmd, ct);
            sw.Stop();
            output.Write(result.IsSuccess
                ? ResponseEnvelopeFactory.Success("symbol edit", result.Value, sw.ElapsedMilliseconds)
                : ResponseEnvelopeFactory.Failure("symbol edit", result.Errors, sw.ElapsedMilliseconds));
        }
        catch (Exception ex) { sw.Stop(); output.Write(ResponseEnvelopeFactory.Exception("symbol edit", ex, sw.ElapsedMilliseconds)); }
    }

    /// <summary>Get symbol source plus signatures of all types it directly uses.</summary>
    /// <param name="file">Path to the C# file.</param>
    /// <param name="line">Line number of the symbol.</param>
    /// <param name="symbol">Symbol name.</param>
    [Command("symbol context")]
    public async Task ContextAsync(
        string file,
        int line,
        string symbol,
        CancellationToken ct = default)
    {
        var query = new SymbolContextQuery(file, line, symbol);
        if (await TryForwardAsync("symbol-context", query, ct)) return;
        var sw = Stopwatch.StartNew();
        try
        {
            var result = await queryMediator.QueryAsync(query, cancellationToken: ct);
            sw.Stop();
            output.Write(result.IsSuccess
                ? ResponseEnvelopeFactory.Success("symbol context", result.Value, sw.ElapsedMilliseconds)
                : ResponseEnvelopeFactory.Failure("symbol context", result.Errors, sw.ElapsedMilliseconds));
        }
        catch (Exception ex) { sw.Stop(); output.Write(ResponseEnvelopeFactory.Exception("symbol context", ex, sw.ElapsedMilliseconds)); }
    }

    /// <summary>Go to the concrete implementation(s) of an interface member.</summary>
    /// <param name="file">Path to the C# file.</param>
    /// <param name="line">Line number of the symbol.</param>
    /// <param name="symbol">Symbol name.</param>
    [Command("symbol goto-implementation")]
    public async Task GotoImplementationAsync(
        string file,
        int line,
        string symbol,
        CancellationToken ct = default)
    {
        var query = new GotoImplementationQuery(file, line, symbol);
        if (await TryForwardAsync("symbol-goto-implementation", query, ct)) return;
        var sw = Stopwatch.StartNew();
        try
        {
            var result = await queryMediator.QueryAsync(query, cancellationToken: ct);
            sw.Stop();
            output.Write(result.IsSuccess
                ? ResponseEnvelopeFactory.Success("symbol goto-implementation", result.Value, sw.ElapsedMilliseconds)
                : ResponseEnvelopeFactory.Failure("symbol goto-implementation", result.Errors, sw.ElapsedMilliseconds));
        }
        catch (Exception ex) { sw.Stop(); output.Write(ResponseEnvelopeFactory.Exception("symbol goto-implementation", ex, sw.ElapsedMilliseconds)); }
    }

    /// <summary>Count references to a symbol without loading all locations.</summary>
    /// <param name="file">Path to the C# file.</param>
    /// <param name="line">Line number of the symbol.</param>
    /// <param name="symbol">Symbol name.</param>
    [Command("symbol reference-count")]
    public async Task ReferenceCountAsync(
        string file,
        int line,
        string symbol,
        CancellationToken ct = default)
    {
        var query = new ReferenceCountQuery(file, line, symbol);
        if (await TryForwardAsync("symbol-reference-count", query, ct)) return;
        var sw = Stopwatch.StartNew();
        try
        {
            var result = await queryMediator.QueryAsync(query, cancellationToken: ct);
            sw.Stop();
            output.Write(result.IsSuccess
                ? ResponseEnvelopeFactory.Success("symbol reference-count", result.Value, sw.ElapsedMilliseconds)
                : ResponseEnvelopeFactory.Failure("symbol reference-count", result.Errors, sw.ElapsedMilliseconds));
        }
        catch (Exception ex) { sw.Stop(); output.Write(ResponseEnvelopeFactory.Exception("symbol reference-count", ex, sw.ElapsedMilliseconds)); }
    }
}
