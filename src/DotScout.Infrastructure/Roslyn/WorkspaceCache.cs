using System.Text.Json;

namespace DotScout.Infrastructure.Roslyn;

internal sealed class WorkspaceCache
{
    private readonly string _cacheDir;
    private const string CacheFileName = "workspace-fingerprint.json";

    public WorkspaceCache(string cacheDir)
    {
        _cacheDir = cacheDir;
    }

    public bool IsValid(string projectRoot)
    {
        var cachePath = Path.Combine(_cacheDir, CacheFileName);
        if (!File.Exists(cachePath)) return false;

        try
        {
            var saved = JsonSerializer.Deserialize<Dictionary<string, long>>(
                File.ReadAllText(cachePath)) ?? new();

            var current = BuildFingerprint(projectRoot);
            return saved.Count == current.Count &&
                   saved.All(kv => current.TryGetValue(kv.Key, out var v) && v == kv.Value);
        }
        catch { return false; }
    }

    public void Save(string projectRoot)
    {
        Directory.CreateDirectory(_cacheDir);
        var fingerprint = BuildFingerprint(projectRoot);
        File.WriteAllText(
            Path.Combine(_cacheDir, CacheFileName),
            JsonSerializer.Serialize(fingerprint));
    }

    public void Invalidate()
    {
        var cachePath = Path.Combine(_cacheDir, CacheFileName);
        if (File.Exists(cachePath))
            File.Delete(cachePath);
    }

    private static Dictionary<string, long> BuildFingerprint(string root)
    {
        var result = new Dictionary<string, long>();
        foreach (var file in Directory.GetFiles(root, "*.cs", SearchOption.AllDirectories))
        {
            var info = new FileInfo(file);
            result[file] = info.LastWriteTimeUtc.Ticks;
        }
        return result;
    }
}
