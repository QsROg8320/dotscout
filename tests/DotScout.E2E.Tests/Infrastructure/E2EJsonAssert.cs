using System.Text.Json;

namespace DotScout.E2E.Tests.Infrastructure;

public static class E2EJsonAssert
{
    public static JsonElement Parse(string json)
        => JsonDocument.Parse(json).RootElement;

    public static bool IsSuccess(JsonElement root) =>
        root.TryGetProperty("ok", out var ok) && ok.GetBoolean();

    public static JsonElement GetData(JsonElement root) =>
        root.GetProperty("data");

    public static string GetCommand(JsonElement root) =>
        root.GetProperty("command").GetString()!;

    public static IReadOnlyList<JsonElement> GetErrors(JsonElement root) =>
        root.TryGetProperty("errors", out var errors)
            ? errors.EnumerateArray().ToList()
            : [];
}
