using ConsoleAppFramework;
using DotScout.Application.Commands.File;
using DotScout.Application.Commands.Refactor;
using DotScout.Cli.Output;
using DotScout.Cli.Server;
using LiteBus.Commands.Abstractions;
using System.Diagnostics;
using LiteBus.Queries.Abstractions;

namespace DotScout.Cli.Commands;

public class RefactorCommands(ICommandMediator commandMediator, JsonOutputFormatter output, ServerProxy? proxy = null)
{
    private async Task<bool> TryForwardAsync<T>(string cmd, T args, CancellationToken ct)
        => proxy != null && await proxy.TrySendAsync(cmd, args, output, ct);

    /// <summary>Rename a symbol across the project.</summary>
    /// <param name="file">File containing the symbol definition.</param>
    /// <param name="line">Line number of the symbol.</param>
    /// <param name="symbol">Current symbol name.</param>
    /// <param name="newName">New name for the symbol.</param>
    [Command("refactor rename")]
    public async Task RenameAsync(
        string file, int line, string symbol, string newName,
        CancellationToken ct = default)
    {
        var cmd = new RenameSymbolCommand(file, line, symbol, newName);
        if (await TryForwardAsync("refactor-rename", cmd, ct)) return;
        var sw = Stopwatch.StartNew();
        try
        {
            var result = await commandMediator.SendAsync(cmd, ct);
            sw.Stop();
            output.Write(result.IsSuccess
                ? ResponseEnvelopeFactory.Success("refactor rename", result.Value, sw.ElapsedMilliseconds)
                : ResponseEnvelopeFactory.Failure("refactor rename", result.Errors, sw.ElapsedMilliseconds));
        }
        catch (Exception ex) { sw.Stop(); output.Write(ResponseEnvelopeFactory.Exception("refactor rename", ex, sw.ElapsedMilliseconds)); }
    }

    /// <summary>Add a using directive to a file.</summary>
    /// <param name="file">Path to the C# file.</param>
    /// <param name="ns">Namespace to add (e.g. System.Text.Json).</param>
    [Command("refactor add-using")]
    public async Task AddUsingAsync(string file, string ns, CancellationToken ct = default)
    {
        var cmd = new AddUsingCommand(file, ns);
        if (await TryForwardAsync("refactor-add-using", cmd, ct)) return;
        var sw = Stopwatch.StartNew();
        try
        {
            var result = await commandMediator.SendAsync(cmd, ct);
            sw.Stop();
            output.Write(result.IsSuccess
                ? ResponseEnvelopeFactory.Success("refactor add-using", result.Value, sw.ElapsedMilliseconds)
                : ResponseEnvelopeFactory.Failure("refactor add-using", result.Errors, sw.ElapsedMilliseconds));
        }
        catch (Exception ex) { sw.Stop(); output.Write(ResponseEnvelopeFactory.Exception("refactor add-using", ex, sw.ElapsedMilliseconds)); }
    }

    /// <summary>Remove a using directive from a file.</summary>
    /// <param name="file">Path to the C# file.</param>
    /// <param name="ns">Namespace to remove.</param>
    [Command("refactor remove-using")]
    public async Task RemoveUsingAsync(string file, string ns, CancellationToken ct = default)
    {
        var cmd = new RemoveUsingCommand(file, ns);
        if (await TryForwardAsync("refactor-remove-using", cmd, ct)) return;
        var sw = Stopwatch.StartNew();
        try
        {
            var result = await commandMediator.SendAsync(cmd, ct);
            sw.Stop();
            output.Write(result.IsSuccess
                ? ResponseEnvelopeFactory.Success("refactor remove-using", result.Value, sw.ElapsedMilliseconds)
                : ResponseEnvelopeFactory.Failure("refactor remove-using", result.Errors, sw.ElapsedMilliseconds));
        }
        catch (Exception ex) { sw.Stop(); output.Write(ResponseEnvelopeFactory.Exception("refactor remove-using", ex, sw.ElapsedMilliseconds)); }
    }

    /// <summary>Create a new C# file from a template.</summary>
    /// <param name="file">Path for the new file.</param>
    /// <param name="kind">Type kind: class, interface, enum, record, struct.</param>
    /// <param name="name">Type name.</param>
    /// <param name="namespace">Namespace (default: MyApp).</param>
    [Command("file create")]
    public async Task CreateFileAsync(
        string file, string kind, string name,
        string? @namespace = null,
        CancellationToken ct = default)
    {
        var cmd = new CreateFileCommand(file, kind, name, @namespace);
        if (await TryForwardAsync("file-create", cmd, ct)) return;
        var sw = Stopwatch.StartNew();
        try
        {
            var result = await commandMediator.SendAsync(cmd, ct);
            sw.Stop();
            output.Write(result.IsSuccess
                ? ResponseEnvelopeFactory.Success("file create", result.Value, sw.ElapsedMilliseconds)
                : ResponseEnvelopeFactory.Failure("file create", result.Errors, sw.ElapsedMilliseconds));
        }
        catch (Exception ex) { sw.Stop(); output.Write(ResponseEnvelopeFactory.Exception("file create", ex, sw.ElapsedMilliseconds)); }
    }

    /// <summary>Write content to a file (full overwrite).</summary>
    /// <param name="file">Path to the file.</param>
    /// <param name="content">New file content.</param>
    [Command("file write")]
    public async Task WriteFileAsync(string file, string content, CancellationToken ct = default)
    {
        var cmd = new WriteFileCommand(file, ContentHelper.UnescapeContent(content));
        if (await TryForwardAsync("file-write", cmd, ct)) return;
        var sw = Stopwatch.StartNew();
        try
        {
            var result = await commandMediator.SendAsync(cmd, ct);
            sw.Stop();
            output.Write(result.IsSuccess
                ? ResponseEnvelopeFactory.Success("file write", result.Value, sw.ElapsedMilliseconds)
                : ResponseEnvelopeFactory.Failure("file write", result.Errors, sw.ElapsedMilliseconds));
        }
        catch (Exception ex) { sw.Stop(); output.Write(ResponseEnvelopeFactory.Exception("file write", ex, sw.ElapsedMilliseconds)); }
    }

    /// <summary>Generate boilerplate code for a type.</summary>
    /// <param name="file">Path to the C# file.</param>
    /// <param name="type">Type name to generate code for.</param>
    /// <param name="kind">What to generate: ctor, tostring, equals, dispose, interface-stubs.</param>
    [Command("refactor generate")]
    public async Task GenerateAsync(string file, string type, string kind, CancellationToken ct = default)
    {
        var cmd = new GenerateCodeCommand(file, type, kind);
        if (await TryForwardAsync("refactor-generate", cmd, ct)) return;
        var sw = Stopwatch.StartNew();
        try
        {
            var result = await commandMediator.SendAsync(cmd, ct);
            sw.Stop();
            output.Write(result.IsSuccess
                ? ResponseEnvelopeFactory.Success("refactor generate", result.Value, sw.ElapsedMilliseconds)
                : ResponseEnvelopeFactory.Failure("refactor generate", result.Errors, sw.ElapsedMilliseconds));
        }
        catch (Exception ex) { sw.Stop(); output.Write(ResponseEnvelopeFactory.Exception("refactor generate", ex, sw.ElapsedMilliseconds)); }
    }

    /// <summary>Extract a block of lines into a new private method.</summary>
    /// <param name="file">Path to the C# file.</param>
    /// <param name="from">Start line of the block (1-based).</param>
    /// <param name="to">End line of the block (1-based, inclusive).</param>
    /// <param name="name">Name for the extracted method.</param>
    /// <param name="dryRun">-d, Preview changes without writing.</param>
    [Command("refactor extract-method")]
    public async Task ExtractMethodAsync(
        string file, int from, int to, string name,
        bool dryRun = false,
        CancellationToken ct = default)
    {
        var cmd = new ExtractMethodCommand(file, from, to, name, dryRun);
        if (await TryForwardAsync("refactor-extract-method", cmd, ct)) return;
        var sw = Stopwatch.StartNew();
        try
        {
            var result = await commandMediator.SendAsync(cmd, ct);
            sw.Stop();
            output.Write(result.IsSuccess
                ? ResponseEnvelopeFactory.Success("refactor extract-method", result.Value, sw.ElapsedMilliseconds)
                : ResponseEnvelopeFactory.Failure("refactor extract-method", result.Errors, sw.ElapsedMilliseconds));
        }
        catch (Exception ex)
        {
            sw.Stop();
            output.Write(ResponseEnvelopeFactory.Exception("refactor extract-method", ex, sw.ElapsedMilliseconds));
        }
    }

    /// <summary>Move a type declaration to a new file named after the type.</summary>
    /// <param name="file">Source file containing the type.</param>
    /// <param name="symbol">Type name to move.</param>
    /// <param name="line">Line number to disambiguate (optional).</param>
    /// <param name="dest">Destination file path (default: same dir, TypeName.cs).</param>
    /// <param name="dryRun">Preview without writing.</param>
    [Command("refactor move-to-file")]
    public async Task MoveToFileAsync(
        string file,
        string symbol,
        int? line = null,
        string? dest = null,
        bool dryRun = false,
        CancellationToken ct = default)
    {
        var cmd = new MoveToFileCommand(file, symbol, line, dest, dryRun);
        if (await TryForwardAsync("refactor-move-to-file", cmd, ct)) return;
        var sw = Stopwatch.StartNew();
        try
        {
            var result = await commandMediator.SendAsync(cmd, ct);
            sw.Stop();
            output.Write(result.IsSuccess
                ? ResponseEnvelopeFactory.Success("refactor move-to-file", result.Value, sw.ElapsedMilliseconds)
                : ResponseEnvelopeFactory.Failure("refactor move-to-file", result.Errors, sw.ElapsedMilliseconds));
        }
        catch (Exception ex) { sw.Stop(); output.Write(ResponseEnvelopeFactory.Exception("refactor move-to-file", ex, sw.ElapsedMilliseconds)); }
    }

    /// <summary>Convert between expression body and block body.</summary>
    /// <param name="file">Path to the C# file.</param>
    /// <param name="line">Line number of the method or property.</param>
    /// <param name="symbol">Symbol name.</param>
    [Command("refactor convert-body")]
    public async Task ConvertBodyAsync(
        string file,
        int line,
        string symbol,
        CancellationToken ct = default)
    {
        var cmd = new ConvertBodyCommand(file, line, symbol);
        if (await TryForwardAsync("refactor-convert-body", cmd, ct)) return;
        var sw = Stopwatch.StartNew();
        try
        {
            var result = await commandMediator.SendAsync(cmd, ct);
            sw.Stop();
            output.Write(result.IsSuccess
                ? ResponseEnvelopeFactory.Success("refactor convert-body", result.Value, sw.ElapsedMilliseconds)
                : ResponseEnvelopeFactory.Failure("refactor convert-body", result.Errors, sw.ElapsedMilliseconds));
        }
        catch (Exception ex) { sw.Stop(); output.Write(ResponseEnvelopeFactory.Exception("refactor convert-body", ex, sw.ElapsedMilliseconds)); }
    }

    /// <summary>Encapsulate a field as a public property with getter and setter.</summary>
    /// <param name="file">Path to the C# file.</param>
    /// <param name="line">Line number of the field.</param>
    /// <param name="symbol">Field name.</param>
    [Command("refactor encapsulate-field")]
    public async Task EncapsulateFieldAsync(
        string file,
        int line,
        string symbol,
        CancellationToken ct = default)
    {
        var cmd = new EncapsulateFieldCommand(file, line, symbol);
        if (await TryForwardAsync("refactor-encapsulate-field", cmd, ct)) return;
        var sw = Stopwatch.StartNew();
        try
        {
            var result = await commandMediator.SendAsync(cmd, ct);
            sw.Stop();
            output.Write(result.IsSuccess
                ? ResponseEnvelopeFactory.Success("refactor encapsulate-field", result.Value, sw.ElapsedMilliseconds)
                : ResponseEnvelopeFactory.Failure("refactor encapsulate-field", result.Errors, sw.ElapsedMilliseconds));
        }
        catch (Exception ex) { sw.Stop(); output.Write(ResponseEnvelopeFactory.Exception("refactor encapsulate-field", ex, sw.ElapsedMilliseconds)); }
    }
}
