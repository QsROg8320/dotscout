using DotScout.Domain.Entities;
using DotScout.Domain.ValueObjects;

namespace DotScout.Domain.Ports;

public interface IFileRepository
{
    Task<IReadOnlyList<LineEntry>> ReadLinesAsync(
        FilePath path, int? from, int? to, CancellationToken ct = default);

    Task<int> GetLineTotalAsync(FilePath path, CancellationToken ct = default);

    Task WriteFileAsync(FilePath path, string content, CancellationToken ct = default);

    Task<IReadOnlyList<string>> ListFilesAsync(
        string rootDir, string glob, CancellationToken ct = default);

    Task<(IReadOnlyList<FileSearchMatch> Matches, int Total)> SearchAsync(
        string rootDir, string pattern, bool useRegex, string fileGlob,
        int offset, int limit, CancellationToken ct = default);

    Task CreateFileAsync(FilePath path, string content, CancellationToken ct = default);
}
