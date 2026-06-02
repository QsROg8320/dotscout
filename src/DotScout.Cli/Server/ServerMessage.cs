using System.Text.Json;

namespace DotScout.Cli.Server;

public sealed record ServerRequest(string Id, string Cmd, bool Plain, JsonElement Args);

public sealed record ServerResponse(string Id, bool Ok, string? Content);
