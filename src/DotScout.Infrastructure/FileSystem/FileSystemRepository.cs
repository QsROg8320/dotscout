using DotScout.Domain.Entities;
using DotScout.Domain.Ports;
using DotScout.Domain.ValueObjects;
using Microsoft.Extensions.FileSystemGlobbing;
using Microsoft.Extensions.FileSystemGlobbing.Abstractions;

namespace DotScout.Infrastructure.FileSystem;

internal sealed class FileSystemRepository : IFileRepository
{
    public async Task<IReadOnlyList<LineEntry>> ReadLinesAsync(
        FilePath path, int? from, int? to, CancellationToken ct = default)
    {
        var lines = await File.ReadAllLinesAsync(path.Value, ct);
        int startIdx = (from.HasValue ? from.Value - 1 : 0);
        int endIdx = (to.HasValue ? Math.Min(to.Value - 1, lines.Length - 1) : lines.Length - 1);
        startIdx = Math.Max(0, startIdx);
        var result = new List<LineEntry>();
        for (int i = startIdx; i <= endIdx; i++)
            result.Add(new LineEntry(i + 1, lines[i]));
        return result;
    }

    public async Task<int> GetLineTotalAsync(FilePath path, CancellationToken ct = default)
    {
        var lines = await File.ReadAllLinesAsync(path.Value, ct);
        return lines.Length;
    }

    public async Task WriteFileAsync(FilePath path, string content, CancellationToken ct = default)
    {
        var tmp = path.Value + ".dotscout.tmp";
        await File.WriteAllTextAsync(tmp, content, ct);
        File.Move(tmp, path.Value, overwrite: true);
    }

    public Task<IReadOnlyList<string>> ListFilesAsync(
        string rootDir, string glob, CancellationToken ct = default)
    {
        var matcher = new Matcher();
        matcher.AddInclude(string.IsNullOrWhiteSpace(glob) ? "**/*.cs" : glob);
        // Always exclude generated/build output directories
        matcher.AddExclude("**/obj/**");
        matcher.AddExclude("**/bin/**");
        matcher.AddExclude("**/.dotscout/**");
        var result = matcher.Execute(new DirectoryInfoWrapper(new DirectoryInfo(rootDir)));
        IReadOnlyList<string> files = result.Files
            .Select(f => Path.Combine(rootDir, f.Path))
            .ToList();
        return Task.FromResult(files);
    }

    public async Task<(IReadOnlyList<FileSearchMatch> Matches, int Total)> SearchAsync(
        string rootDir, string pattern, bool useRegex, string fileGlob,
        int offset, int limit, CancellationToken ct = default)
    {
        var files = await ListFilesAsync(rootDir,
            string.IsNullOrWhiteSpace(fileGlob) ? "**/*.cs" : fileGlob, ct);

        var regex = useRegex
            ? new System.Text.RegularExpressions.Regex(pattern,
                System.Text.RegularExpressions.RegexOptions.Compiled)
            : null;

        var allMatches = new List<FileSearchMatch>();
        foreach (var file in files)
        {
            ct.ThrowIfCancellationRequested();
            var lines = await File.ReadAllLinesAsync(file, ct);
            for (int i = 0; i < lines.Length; i++)
            {
                bool matched = regex != null
                    ? regex.IsMatch(lines[i])
                    : lines[i].Contains(pattern, StringComparison.Ordinal);
                if (matched)
                {
                    int col = regex != null
                        ? (regex.Match(lines[i]).Index + 1)
                        : (lines[i].IndexOf(pattern, StringComparison.Ordinal) + 1);
                    allMatches.Add(new FileSearchMatch(file, i + 1, col, lines[i].Trim()));
                }
            }
        }

        int total = allMatches.Count;
        var page = allMatches.Skip(offset).Take(limit).ToList();
        return (page, total);
    }

    public Task CreateFileAsync(FilePath path, string content, CancellationToken ct = default)
    {
        var dir = Path.GetDirectoryName(path.Value);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);
        return File.WriteAllTextAsync(path.Value, content, ct);
    }
}
