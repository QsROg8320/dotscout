using System.Text.Json;
using System.Text.Json.Serialization;

namespace DotScout.Cli.Output;

/// <summary>
/// Writes human-readable plain-text output.
/// Errors go to <paramref name="stderr"/>; successful data (pretty JSON) goes to <paramref name="stdout"/>.
/// Both default to the process Console streams.
/// </summary>
public sealed class PlainOutputFormatter
{
    private static readonly JsonSerializerOptions DataOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };

    public void Write(ResponseEnvelope envelope,
        TextWriter? stdout = null, TextWriter? stderr = null)
    {
        stdout ??= Console.Out;
        stderr ??= Console.Error;

        if (!envelope.Ok)
        {
            foreach (var e in envelope.Errors)
            {
                stderr.WriteLine($"Error [{e.Code}]: {e.Message}");
                if (e.Hint != null)
                    stderr.WriteLine($"Hint: {e.Hint}");
            }
            return;
        }

        if (envelope.Data is not null)
            stdout.WriteLine(JsonSerializer.Serialize(envelope.Data, DataOptions));
    }
}
