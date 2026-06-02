using System.ComponentModel;
using System.Text.Json;
using System.Text.Json.Serialization;
using DotScout.Application.Commands.File;
using DotScout.Application.Commands.Refactor;
using DotScout.Application.Commands.Symbol;
using DotScout.Application.Queries.Check;
using DotScout.Application.Queries.Decompile;
using DotScout.Application.Queries.File;
using DotScout.Application.Queries.Inspect;
using DotScout.Application.Queries.Symbol;
using DotScout.Domain.Enums;
using LiteBus.Commands.Abstractions;
using LiteBus.Queries.Abstractions;
using ModelContextProtocol.Server;

namespace DotScout.Cli.Mcp;

[McpServerToolType]
public sealed class McpTools(IQueryMediator queryMediator, ICommandMediator commandMediator)
{
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = false,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };

    private static string Serialize(object? value) => JsonSerializer.Serialize(value, JsonOpts);

    [McpServerTool, Description("Read a C# file with line numbers. Supports range or pagination.")]
    public async Task<string> FileRead(
        [Description("Absolute path to the C# file")] string file,
        [Description("Start line (1-based)")] int? from = null,
        [Description("End line (1-based inclusive)")] int? to = null,
        [Description("Page number (alternative to from/to)")] int? page = null,
        [Description("Lines per page")] int? pageSize = null,
        CancellationToken ct = default)
    {
        var r = await queryMediator.QueryAsync(new ReadFileQuery(file, from, to, page, pageSize), ct);
        return Serialize(r.IsSuccess ? (object)r.Value : new { error = r.Errors[0].Message });
    }

    [McpServerTool, Description("List C# files in a directory.")]
    public async Task<string> FileList(
        [Description("Root directory")] string dir,
        [Description("Glob pattern")] string? pattern = null,
        [Description("Skip first N")] int offset = 0,
        [Description("Max files")] int limit = 100,
        CancellationToken ct = default)
    {
        var r = await queryMediator.QueryAsync(new ListFilesQuery(dir, pattern, offset, limit), ct);
        return Serialize(r.IsSuccess ? (object)r.Value : new { error = r.Errors[0].Message });
    }

    [McpServerTool, Description("Search text or regex across C# files.")]
    public async Task<string> FileSearch(
        [Description("Root directory")] string dir,
        [Description("Search pattern")] string pattern,
        [Description("Treat as regex")] bool regex = false,
        [Description("File glob filter")] string? fileGlob = null,
        [Description("Skip first N")] int offset = 0,
        [Description("Max results")] int limit = 50,
        CancellationToken ct = default)
    {
        var r = await queryMediator.QueryAsync(new SearchFilesQuery(dir, pattern, regex, fileGlob, offset, limit), ct);
        return Serialize(r.IsSuccess ? (object)r.Value : new { error = r.Errors[0].Message });
    }

    [McpServerTool, Description("Write content to a file (full overwrite).")]
    public async Task<string> FileWrite(
        [Description("Absolute path to the file")] string file,
        [Description("New file content")] string content,
        CancellationToken ct = default)
    {
        var r = await commandMediator.SendAsync(new WriteFileCommand(file, content), ct);
        return Serialize(r.IsSuccess ? (object)r.Value : new { error = r.Errors[0].Message });
    }

    [McpServerTool, Description("Create a new C# file. Kind: class, interface, enum, record, struct.")]
    public async Task<string> FileCreate(
        [Description("Path for the new file")] string file,
        [Description("Type kind")] string kind,
        [Description("Type name")] string name,
        [Description("Namespace")] string? ns = null,
        CancellationToken ct = default)
    {
        var r = await commandMediator.SendAsync(new CreateFileCommand(file, kind, name, ns), ct);
        return Serialize(r.IsSuccess ? (object)r.Value : new { error = r.Errors[0].Message });
    }

    [McpServerTool, Description("List all symbols in a C# file.")]
    public async Task<string> SymbolList(
        [Description("Absolute path to the C# file")] string file,
        [Description("Filter by kind: Class, Method, Property, Field, Interface, Enum")] string? kind = null,
        [Description("Include members")] bool includeMembers = false,
        [Description("Max symbols")] int limit = 100,
        [Description("Skip first N")] int offset = 0,
        CancellationToken ct = default)
    {
        var r = await queryMediator.QueryAsync(new ListSymbolsQuery(file, kind, includeMembers, limit, offset), ct);
        return Serialize(r.IsSuccess ? (object)r.Value : new { error = r.Errors[0].Message });
    }

    [McpServerTool, Description("Read the source of a specific symbol.")]
    public async Task<string> SymbolRead(
        [Description("Absolute path to the C# file")] string file,
        [Description("Symbol name")] string symbol,
        [Description("Line to disambiguate overloads")] int? line = null,
        CancellationToken ct = default)
    {
        var r = await queryMediator.QueryAsync(new ReadSymbolQuery(file, symbol, line), ct);
        return Serialize(r.IsSuccess ? (object)r.Value : new { error = r.Errors[0].Message });
    }

    [McpServerTool, Description("Find all usages of a symbol across the project.")]
    public async Task<string> SymbolFindUsages(
        [Description("File containing the symbol")] string file,
        [Description("Line number")] int line,
        [Description("Symbol name")] string symbol,
        [Description("Max usages")] int limit = 50,
        [Description("Skip first N")] int offset = 0,
        CancellationToken ct = default)
    {
        var r = await queryMediator.QueryAsync(new FindUsagesQuery(file, line, symbol, limit, offset), ct);
        return Serialize(r.IsSuccess ? (object)r.Value : new { error = r.Errors[0].Message });
    }

    [McpServerTool, Description("Replace a method or property implementation.")]
    public async Task<string> SymbolEdit(
        [Description("File path")] string file,
        [Description("Symbol name")] string symbol,
        [Description("New full declaration (signature + body)")] string content,
        [Description("Line hint for overloads")] int? line = null,
        [Description("Preview without writing")] bool dryRun = false,
        CancellationToken ct = default)
    {
        var r = await commandMediator.SendAsync(new EditSymbolCommand(file, symbol, line, content, dryRun), ct);
        return Serialize(r.IsSuccess ? (object)r.Value : new { error = r.Errors[0].Message });
    }

    [McpServerTool, Description("Go to the definition of a symbol.")]
    public async Task<string> SymbolGotoDefinition(
        [Description("File path")] string file,
        [Description("Line number")] int line,
        [Description("Symbol name")] string symbol,
        CancellationToken ct = default)
    {
        var r = await queryMediator.QueryAsync(new GotoDefinitionQuery(file, line, symbol), ct);
        return Serialize(r.IsSuccess ? (object)r.Value : new { error = r.Errors[0].Message });
    }

    [McpServerTool, Description("Get full hover information for a symbol.")]
    public async Task<string> SymbolHover(
        [Description("File path")] string file,
        [Description("Line number")] int line,
        [Description("Symbol name")] string symbol,
        CancellationToken ct = default)
    {
        var r = await queryMediator.QueryAsync(new HoverQuery(file, line, symbol), ct);
        return Serialize(r.IsSuccess ? (object)r.Value : new { error = r.Errors[0].Message });
    }

    [McpServerTool, Description("Search symbols by name pattern. Supports wildcards (* ?) and regex.")]
    public async Task<string> SymbolSearch(
        [Description("Name pattern")] string pattern,
        [Description("Kind filter")] string? kind = null,
        [Description("Treat as regex")] bool regex = false,
        [Description("Max results")] int limit = 50,
        [Description("Skip first N")] int offset = 0,
        CancellationToken ct = default)
    {
        var r = await queryMediator.QueryAsync(new SearchSymbolsQuery(pattern, kind, regex, limit, offset), ct);
        return Serialize(r.IsSuccess ? (object)r.Value : new { error = r.Errors[0].Message });
    }

    [McpServerTool, Description("Find all callers of a method.")]
    public async Task<string> InspectCallers(
        [Description("File path")] string file,
        [Description("Line number")] int line,
        [Description("Method name")] string symbol,
        [Description("Max results")] int limit = 50,
        [Description("Skip first N")] int offset = 0,
        CancellationToken ct = default)
    {
        var r = await queryMediator.QueryAsync(new CallersQuery(file, line, symbol, limit, offset), ct);
        return Serialize(r.IsSuccess ? (object)r.Value : new { error = r.Errors[0].Message });
    }

    [McpServerTool, Description("Find all methods called by a method.")]
    public async Task<string> InspectCallees(
        [Description("File path")] string file,
        [Description("Line number")] int line,
        [Description("Method name")] string symbol,
        [Description("Max results")] int limit = 50,
        [Description("Skip first N")] int offset = 0,
        CancellationToken ct = default)
    {
        var r = await queryMediator.QueryAsync(new CalleesQuery(file, line, symbol, limit, offset), ct);
        return Serialize(r.IsSuccess ? (object)r.Value : new { error = r.Errors[0].Message });
    }

    [McpServerTool, Description("Run Roslyn compile check and return diagnostics.")]
    public async Task<string> CheckCompile(
        [Description("Target file (null = whole project)")] string? file = null,
        [Description("Minimum severity: Error, Warning, Info, Hidden")] string severity = "Warning",
        [Description("Max results")] int limit = 50,
        [Description("Skip first N")] int offset = 0,
        CancellationToken ct = default)
    {
        var sev = Enum.TryParse<DiagnosticSeverity>(severity, true, out var s)
            ? s : DiagnosticSeverity.Warning;
        var r = await queryMediator.QueryAsync(new CompileCheckQuery(file, sev, offset, limit), ct);
        return Serialize(r.IsSuccess ? (object)r.Value : new { error = r.Errors[0].Message });
    }

    [McpServerTool, Description("Decompile an external .NET type using ILSpy.")]
    public async Task<string> DecompileType(
        [Description("Fully qualified type name")] string typeName,
        [Description("Assembly filter")] string? assembly = null,
        CancellationToken ct = default)
    {
        var r = await queryMediator.QueryAsync(new DecompileTypeQuery(typeName, assembly), ct);
        return Serialize(r.IsSuccess ? (object)r.Value : new { error = r.Errors[0].Message });
    }

    [McpServerTool, Description("Rename a symbol across the project.")]
    public async Task<string> RefactorRename(
        [Description("File containing the symbol")] string file,
        [Description("Line number")] int line,
        [Description("Current name")] string symbol,
        [Description("New name")] string newName,
        CancellationToken ct = default)
    {
        var r = await commandMediator.SendAsync(new RenameSymbolCommand(file, line, symbol, newName), ct);
        return Serialize(r.IsSuccess ? (object)r.Value : new { error = r.Errors[0].Message });
    }

    [McpServerTool, Description("Extract a block of lines into a new private method.")]
    public async Task<string> RefactorExtractMethod(
        [Description("File path")] string file,
        [Description("Start line (1-based)")] int from,
        [Description("End line (1-based)")] int to,
        [Description("New method name")] string methodName,
        [Description("Preview without writing")] bool dryRun = false,
        CancellationToken ct = default)
    {
        var r = await commandMediator.SendAsync(new ExtractMethodCommand(file, from, to, methodName, dryRun), ct);
        return Serialize(r.IsSuccess ? (object)r.Value : new { error = r.Errors[0].Message });
    }

    [McpServerTool, Description("Get symbol source plus signatures of all types it directly uses. One call instead of multiple round-trips.")]
    public async Task<string> SymbolContext(
        [Description("File path")] string file,
        [Description("Line number")] int line,
        [Description("Symbol name")] string symbol,
        CancellationToken ct = default)
    {
        var r = await queryMediator.QueryAsync(new SymbolContextQuery(file, line, symbol), ct);
        return Serialize(r.IsSuccess ? (object)r.Value : new { error = r.Errors[0].Message });
    }

    [McpServerTool, Description("Go to concrete implementation(s) of an interface member (Ctrl+F12 equivalent).")]
    public async Task<string> SymbolGotoImplementation(
        [Description("File path")] string file,
        [Description("Line number")] int line,
        [Description("Symbol name")] string symbol,
        CancellationToken ct = default)
    {
        var r = await queryMediator.QueryAsync(new GotoImplementationQuery(file, line, symbol), ct);
        return Serialize(r.IsSuccess ? (object)r.Value : new { error = r.Errors[0].Message });
    }

    [McpServerTool, Description("Count references to a symbol without loading all locations.")]
    public async Task<string> SymbolReferenceCount(
        [Description("File path")] string file,
        [Description("Line number")] int line,
        [Description("Symbol name")] string symbol,
        CancellationToken ct = default)
    {
        var r = await queryMediator.QueryAsync(new ReferenceCountQuery(file, line, symbol), ct);
        return Serialize(r.IsSuccess ? (object)r.Value : new { error = r.Errors[0].Message });
    }

    [McpServerTool, Description("Show project metadata: target framework, language version, NuGet packages, project references.")]
    public async Task<string> InspectProjectInfo(
        [Description("Path to .csproj (null = configured project)")] string? projectFile = null,
        CancellationToken ct = default)
    {
        var r = await queryMediator.QueryAsync(new ProjectInfoQuery(projectFile), ct);
        return Serialize(r.IsSuccess ? (object)r.Value : new { error = r.Errors[0].Message });
    }

    [McpServerTool, Description("Show solution structure: projects and their source files.")]
    public async Task<string> InspectSolutionStructure(CancellationToken ct = default)
    {
        var r = await queryMediator.QueryAsync(new SolutionStructureQuery(), ct);
        return Serialize(r.IsSuccess ? (object)r.Value : new { error = r.Errors[0].Message });
    }

    [McpServerTool, Description("Move a type declaration to its own file.")]
    public async Task<string> RefactorMoveToFile(
        [Description("Source file")] string file,
        [Description("Type name to move")] string symbol,
        [Description("Line hint for disambiguation")] int? line = null,
        [Description("Destination file path (default: TypeName.cs in same dir)")] string? dest = null,
        [Description("Preview without writing")] bool dryRun = false,
        CancellationToken ct = default)
    {
        var r = await commandMediator.SendAsync(new MoveToFileCommand(file, symbol, line, dest, dryRun), ct);
        return Serialize(r.IsSuccess ? (object)r.Value : new { error = r.Errors[0].Message });
    }

    [McpServerTool, Description("Convert between expression body (=>) and block body ({}) for a method or property.")]
    public async Task<string> RefactorConvertBody(
        [Description("File path")] string file,
        [Description("Line number of the method/property")] int line,
        [Description("Symbol name")] string symbol,
        CancellationToken ct = default)
    {
        var r = await commandMediator.SendAsync(new ConvertBodyCommand(file, line, symbol), ct);
        return Serialize(r.IsSuccess ? (object)r.Value : new { error = r.Errors[0].Message });
    }

    [McpServerTool, Description("Encapsulate a field as a public property with getter and setter.")]
    public async Task<string> RefactorEncapsulateField(
        [Description("File path")] string file,
        [Description("Line number of the field")] int line,
        [Description("Field name")] string symbol,
        CancellationToken ct = default)
    {
        var r = await commandMediator.SendAsync(new EncapsulateFieldCommand(file, line, symbol), ct);
        return Serialize(r.IsSuccess ? (object)r.Value : new { error = r.Errors[0].Message });
    }
}
