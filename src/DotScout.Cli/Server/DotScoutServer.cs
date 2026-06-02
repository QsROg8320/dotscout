using System.Diagnostics;
using System.IO.Pipes;
using System.Text.Json;
using System.Text.Json.Serialization;
using DotScout.Application.Commands.File;
using DotScout.Application.Commands.Refactor;
using DotScout.Application.Commands.Style;
using DotScout.Application.Commands.Symbol;
using DotScout.Application.Queries.Check;
using DotScout.Application.Queries.Decompile;
using DotScout.Application.Queries.File;
using DotScout.Application.Queries.Inspect;
using DotScout.Application.Queries.Style;
using DotScout.Application.Queries.Symbol;
using DotScout.Cli.Output;
using FluentResults;
using LiteBus.Commands.Abstractions;
using LiteBus.Queries.Abstractions;

namespace DotScout.Cli.Server;

public sealed class DotScoutServer
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };

    private readonly IQueryMediator _q;
    private readonly ICommandMediator _c;
    private readonly JsonOutputFormatter _formatter;
    private DateTime _lastRequest = DateTime.UtcNow;

    public DotScoutServer(IQueryMediator q, ICommandMediator c, JsonOutputFormatter formatter)
    {
        _q = q;
        _c = c;
        _formatter = formatter;
    }

    public async Task RunAsync(string pipeName, CancellationToken ct)
    {
        NamedPipeServerStream pipe;
        try
        {
            pipe = new NamedPipeServerStream(pipeName, PipeDirection.InOut,
                maxNumberOfServerInstances: 1,
                transmissionMode: PipeTransmissionMode.Byte,
                options: PipeOptions.Asynchronous);
        }
        catch (IOException)
        {
            // Another server instance is already running for this pipe — exit silently.
            return;
        }

        StartIdleTimer(ct);

        await using (pipe)
        {
            while (!ct.IsCancellationRequested)
            {
                try
                {
                    await pipe.WaitForConnectionAsync(ct);
                    _lastRequest = DateTime.UtcNow;

                    // Create reader/writer after connection — pipe must be connected first
                    using var reader = new StreamReader(pipe, leaveOpen: true);
                    using var writer = new StreamWriter(pipe, leaveOpen: true);

                    var line = await reader.ReadLineAsync(ct);
                    if (line != null)
                    {
                        var request = JsonSerializer.Deserialize<ServerRequest>(line, JsonOptions);
                        if (request != null)
                        {
                            var response = await DispatchAsync(request, ct);
                            var responseJson = JsonSerializer.Serialize(response, JsonOptions);
                            await writer.WriteLineAsync(responseJson.AsMemory(), ct);
                            await writer.FlushAsync(ct);
                        }
                    }

                    pipe.Disconnect();
                }
                catch (OperationCanceledException) { break; }
                catch { /* ignore per-connection errors, keep accepting */ }
            }
        }
    }

    public async Task<ServerResponse> DispatchAsync(ServerRequest req, CancellationToken ct)
    {
        var args = req.Args;
        try
        {
            return req.Cmd switch
            {
                // Symbol queries
                "symbol-list"         => await Handle(req, _q.QueryAsync(args.Deserialize<ListSymbolsQuery>(JsonOptions)!, ct)),
                "symbol-read"         => await Handle(req, _q.QueryAsync(args.Deserialize<ReadSymbolQuery>(JsonOptions)!, ct)),
                "symbol-find-usages"  => await Handle(req, _q.QueryAsync(args.Deserialize<FindUsagesQuery>(JsonOptions)!, ct)),
                "symbol-resolve-type" => await Handle(req, _q.QueryAsync(args.Deserialize<ResolveTypeQuery>(JsonOptions)!, ct)),
                "symbol-goto-definition" => await Handle(req, _q.QueryAsync(args.Deserialize<GotoDefinitionQuery>(JsonOptions)!, ct)),
                "symbol-search"       => await Handle(req, _q.QueryAsync(args.Deserialize<SearchSymbolsQuery>(JsonOptions)!, ct)),
                "symbol-hover"        => await Handle(req, _q.QueryAsync(args.Deserialize<HoverQuery>(JsonOptions)!, ct)),
                "symbol-edit"              => await HandleCmd(req, _c.SendAsync(args.Deserialize<EditSymbolCommand>(JsonOptions)!, ct)),
                "symbol-reference-count"   => await Handle(req, _q.QueryAsync(args.Deserialize<ReferenceCountQuery>(JsonOptions)!, ct)),
                "symbol-goto-implementation" => await Handle(req, _q.QueryAsync(args.Deserialize<GotoImplementationQuery>(JsonOptions)!, ct)),
                "symbol-context"           => await Handle(req, _q.QueryAsync(args.Deserialize<SymbolContextQuery>(JsonOptions)!, ct)),

                // Inspect queries
                "inspect-callers"      => await Handle(req, _q.QueryAsync(args.Deserialize<CallersQuery>(JsonOptions)!, ct)),
                "inspect-callees"      => await Handle(req, _q.QueryAsync(args.Deserialize<CalleesQuery>(JsonOptions)!, ct)),
                "inspect-inheritance"  => await Handle(req, _q.QueryAsync(args.Deserialize<InheritanceQuery>(JsonOptions)!, ct)),
                "inspect-implementors" => await Handle(req, _q.QueryAsync(args.Deserialize<ImplementorsQuery>(JsonOptions)!, ct)),
                "inspect-overrides"    => await Handle(req, _q.QueryAsync(args.Deserialize<OverridesQuery>(JsonOptions)!, ct)),
                "inspect-dead-code"    => await Handle(req, _q.QueryAsync(args.Deserialize<DeadCodeQuery>(JsonOptions)!, ct)),
                "inspect-dependency"   => await Handle(req, _q.QueryAsync(args.Deserialize<DependencyQuery>(JsonOptions)!, ct)),
                "inspect-metrics"            => await Handle(req, _q.QueryAsync(args.Deserialize<MetricsQuery>(JsonOptions)!, ct)),
                "inspect-project-info"       => await Handle(req, _q.QueryAsync(args.Deserialize<ProjectInfoQuery>(JsonOptions)!, ct)),
                "inspect-solution-structure" => await Handle(req, _q.QueryAsync(args.Deserialize<SolutionStructureQuery>(JsonOptions)!, ct)),

                // Check queries
                "check-compile" => await Handle(req, _q.QueryAsync(args.Deserialize<CompileCheckQuery>(JsonOptions)!, ct)),

                // Style
                "style-check" => await Handle(req, _q.QueryAsync(args.Deserialize<CheckStyleQuery>(JsonOptions)!, ct)),
                "style-show"  => await Handle(req, _q.QueryAsync(args.Deserialize<ShowStyleQuery>(JsonOptions)!, ct)),
                "style-fix"   => await HandleCmd(req, _c.SendAsync(args.Deserialize<FixStyleCommand>(JsonOptions)!, ct)),

                // Decompile queries
                "decompile-type"    => await Handle(req, _q.QueryAsync(args.Deserialize<DecompileTypeQuery>(JsonOptions)!, ct)),
                "decompile-members" => await Handle(req, _q.QueryAsync(args.Deserialize<DecompileMembersQuery>(JsonOptions)!, ct)),

                // File queries & commands
                "file-read"   => await Handle(req, _q.QueryAsync(args.Deserialize<ReadFileQuery>(JsonOptions)!, ct)),
                "file-list"   => await Handle(req, _q.QueryAsync(args.Deserialize<ListFilesQuery>(JsonOptions)!, ct)),
                "file-search" => await Handle(req, _q.QueryAsync(args.Deserialize<SearchFilesQuery>(JsonOptions)!, ct)),
                "file-format" => await HandleCmd(req, _c.SendAsync(args.Deserialize<FormatFileCommand>(JsonOptions)!, ct)),
                "file-create" => await HandleCmd(req, _c.SendAsync(args.Deserialize<CreateFileCommand>(JsonOptions)!, ct)),
                "file-write"  => await HandleCmd(req, _c.SendAsync(args.Deserialize<WriteFileCommand>(JsonOptions)!, ct)),

                // Refactor commands
                "refactor-rename"            => await HandleCmd(req, _c.SendAsync(args.Deserialize<RenameSymbolCommand>(JsonOptions)!, ct)),
                "refactor-add-using"         => await HandleCmd(req, _c.SendAsync(args.Deserialize<AddUsingCommand>(JsonOptions)!, ct)),
                "refactor-remove-using"      => await HandleCmd(req, _c.SendAsync(args.Deserialize<RemoveUsingCommand>(JsonOptions)!, ct)),
                "refactor-generate"          => await HandleCmd(req, _c.SendAsync(args.Deserialize<GenerateCodeCommand>(JsonOptions)!, ct)),
                "refactor-extract-method"    => await HandleCmd(req, _c.SendAsync(args.Deserialize<ExtractMethodCommand>(JsonOptions)!, ct)),
                "refactor-encapsulate-field" => await HandleCmd(req, _c.SendAsync(args.Deserialize<EncapsulateFieldCommand>(JsonOptions)!, ct)),
                "refactor-convert-body"      => await HandleCmd(req, _c.SendAsync(args.Deserialize<ConvertBodyCommand>(JsonOptions)!, ct)),
                "refactor-move-to-file"      => await HandleCmd(req, _c.SendAsync(args.Deserialize<MoveToFileCommand>(JsonOptions)!, ct)),

                "shutdown" => HandleShutdown(req),

                _ => new ServerResponse(req.Id, false,
                    $"{{\"ok\":false,\"errors\":[{{\"code\":\"UNKNOWN_COMMAND\",\"message\":\"Unknown command: {req.Cmd}\"}}]}}")
            };
        }
        catch (Exception ex)
        {
            var cmdName = req.Cmd.Replace('-', ' ');
            return FormatResponse(req, false,
                ResponseEnvelopeFactory.Exception(cmdName, ex, 0));
        }
    }

    private async Task<ServerResponse> Handle<T>(ServerRequest req, Task<Result<T>> resultTask)
    {
        var sw = Stopwatch.StartNew();
        var result = await resultTask;
        sw.Stop();
        var cmdName = req.Cmd.Replace('-', ' ');
        var envelope = result.IsSuccess
            ? ResponseEnvelopeFactory.Success(cmdName, result.Value, sw.ElapsedMilliseconds)
            : ResponseEnvelopeFactory.Failure(cmdName, result.Errors, sw.ElapsedMilliseconds);
        return FormatResponse(req, result.IsSuccess, envelope);
    }

    private async Task<ServerResponse> HandleCmd<T>(ServerRequest req, Task<Result<T>> resultTask)
        => await Handle(req, resultTask);

    private ServerResponse FormatResponse(ServerRequest req, bool ok, ResponseEnvelope envelope)
    {
        var sw = new StringWriter();
        _formatter.Write(envelope, stdout: sw);
        return new ServerResponse(req.Id, ok, sw.ToString().TrimEnd('\r', '\n'));
    }

    private ServerResponse HandleShutdown(ServerRequest req)
    {
        _ = Task.Run(async () => { await Task.Delay(100); Environment.Exit(0); });
        return FormatResponse(req, true, ResponseEnvelopeFactory.Success("shutdown", new { }, 0));
    }

    private void StartIdleTimer(CancellationToken ct)
    {
        _ = Task.Run(async () =>
        {
            while (!ct.IsCancellationRequested)
            {
                await Task.Delay(TimeSpan.FromMinutes(1), ct).ConfigureAwait(false);
                if (DateTime.UtcNow - _lastRequest > TimeSpan.FromMinutes(10))
                {
                    Environment.Exit(0);
                }
            }
        }, ct);
    }
}
