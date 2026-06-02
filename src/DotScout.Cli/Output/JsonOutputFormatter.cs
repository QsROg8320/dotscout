using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace DotScout.Cli.Output;

public sealed class JsonOutputFormatter
{
    private static readonly JsonSerializerOptions SerializeOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };

    private static readonly JsonSerializerOptions WriteOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    // Keys dropped unconditionally
    private static readonly HashSet<string> _dropAlways = new(StringComparer.OrdinalIgnoreCase)
    {
        "durationMs", "command",
        "total", "offset", "limit", "scannedSymbols",
        "pattern",
        "symbol",      // echo of the input symbol name in callers/callees/findUsages
        "declaredAt",  // echo of the input file+line in findUsages
    };

    // Primary result arrays: keep even when empty so "no results" is explicit
    private static readonly HashSet<string> _keepWhenEmpty = new(StringComparer.OrdinalIgnoreCase)
    {
        "results", "symbols", "usages", "callers", "callees",
        "deadSymbols", "diagnostics", "files", "lines"
    };

    // Keys dropped when their value is false
    private static readonly HashSet<string> _dropWhenFalse = new(StringComparer.OrdinalIgnoreCase)
    {
        "hasMore", "isAsync", "isVirtual", "isExternal"
    };

    // Keys dropped when their value is true
    private static readonly HashSet<string> _dropWhenTrue = new(StringComparer.OrdinalIgnoreCase)
    {
        "ok"  // ok:true is redundant — data present + no errors implies success
    };

    // Keys dropped when their integer value is 0
    private static readonly HashSet<string> _dropWhenZero = new(StringComparer.OrdinalIgnoreCase)
    {
        "lines"  // FileInfo.Lines is always 0 (we skip counting for perf)
    };

    // String key→value pairs to drop (key: value to suppress)
    private static readonly Dictionary<string, string> _dropWhenValue =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["scope"] = "project"  // "project" is the default; only "method" is interesting
        };

    private readonly PlainOutputFormatter _plain;
    private readonly bool _isPlain;

    public JsonOutputFormatter(bool plain = false)
    {
        _isPlain = plain;
        _plain   = new PlainOutputFormatter();
    }

    public void WriteRaw(string content, TextWriter? stdout = null)
    {
        (stdout ?? Console.Out).WriteLine(content);
    }

    public void Write(ResponseEnvelope envelope,
        TextWriter? stdout = null, TextWriter? stderr = null)
    {
        if (_isPlain)
        {
            _plain.Write(envelope, stdout, stderr);
            return;
        }

        var node = JsonSerializer.SerializeToNode(envelope, SerializeOptions);
        Compact(node);
        (stdout ?? Console.Out).WriteLine(node?.ToJsonString(WriteOptions));
    }

    private static void Compact(JsonNode? node)
    {
        if (node is JsonObject obj)
        {
            var toRemove = new List<string>();

            foreach (var (key, val) in obj)
            {
                if (ShouldDrop(key, val))
                {
                    toRemove.Add(key);
                    continue;
                }
                Compact(val);
            }

            foreach (var k in toRemove)
                obj.Remove(k);

            // startLine + endLine → loc: "34-45" or "34"
            var start = obj["startLine"];
            var end   = obj["endLine"];
            if (start is not null || end is not null)
            {
                int from = start?.GetValue<int>() ?? 0;
                int to   = end?.GetValue<int>()   ?? 0;
                obj.Remove("startLine");
                obj.Remove("endLine");
                if (from > 0)
                    obj["loc"] = to > 0 && to != from ? $"{from}-{to}" : $"{from}";
            }

            // name + fullName → keep only fullName
            if (obj["name"] is not null && obj["fullName"] is not null)
                obj.Remove("name");
        }
        else if (node is JsonArray arr)
        {
            // LineEntry items: [{lineNumber, text}, ...] → ["34: text", ...]
            for (int i = 0; i < arr.Count; i++)
            {
                if (arr[i] is JsonObject item
                    && item["lineNumber"] is JsonValue lnVal
                    && item["text"]       is JsonValue txVal)
                {
                    arr[i] = JsonValue.Create($"{lnVal.GetValue<int>()}: {txVal.GetValue<string>()}");
                }
                else
                {
                    Compact(arr[i]);
                }
            }
        }
    }

    private static bool ShouldDrop(string key, JsonNode? value)
    {
        if (value is null) return true;
        if (_dropAlways.Contains(key)) return true;
        if (value is JsonArray arr && arr.Count == 0 && !_keepWhenEmpty.Contains(key)) return true;

        if (value is JsonValue jv)
        {
            if (_dropWhenFalse.Contains(key) && jv.TryGetValue<bool>(out var b) && !b) return true;
            if (_dropWhenTrue.Contains(key)  && jv.TryGetValue<bool>(out var bt) && bt) return true;
            if (_dropWhenZero.Contains(key)  && jv.TryGetValue<int>(out var n) && n == 0) return true;
            if (jv.TryGetValue<string>(out var s))
            {
                if (s == string.Empty) return true;
                if (_dropWhenValue.TryGetValue(key, out var suppress) && s == suppress) return true;
            }
        }

        return false;
    }
}
