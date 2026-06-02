using DotScout.Application.Common;
using DotScout.Domain.Ports;
using FluentResults;
using FluentValidation;
using LiteBus.Queries.Abstractions;

namespace DotScout.Application.Queries.File;

public sealed record ListFilesQuery(
    string RootDir,
    string? Glob,
    int Offset = 0,
    int Limit = 100) : IQuery<Result<ListFilesResult>>;

public sealed record ListFilesResult(
    string RootDir,
    IReadOnlyList<FileInfo> Files,
    int Total,
    int Offset,
    int Limit,
    bool HasMore);

public sealed record FileInfo(string Path, long Lines, DateTimeOffset LastModified);

public sealed class ListFilesQueryValidator : AbstractValidator<ListFilesQuery>
{
    public ListFilesQueryValidator()
    {
        RuleFor(x => x.RootDir).NotEmpty();
        RuleFor(x => x.Limit).InclusiveBetween(1, 500);
        RuleFor(x => x.Offset).GreaterThanOrEqualTo(0);
    }
}

public sealed class ListFilesQueryHandler : IQueryHandler<ListFilesQuery, Result<ListFilesResult>>
{
    private readonly IFileRepository _files;
    public ListFilesQueryHandler(IFileRepository files) => _files = files;

    public async Task<Result<ListFilesResult>> HandleAsync(ListFilesQuery query, CancellationToken ct)
    {
        if (!Directory.Exists(query.RootDir))
            return Result.Fail(new AppError("DIR_NOT_FOUND", $"Directory not found: {query.RootDir}"));

        var all = await _files.ListFilesAsync(query.RootDir, query.Glob ?? "**/*.cs", ct);
        var total = all.Count;
        var page = all.Skip(query.Offset).Take(query.Limit).ToList();

        var infos = page.Select(f =>
        {
            var info = new System.IO.FileInfo(f);
            // line count is expensive, skip for listing
            return new FileInfo(f, 0, info.LastWriteTimeUtc);
        }).ToList();

        return Result.Ok(new ListFilesResult(
            query.RootDir, infos, total, query.Offset, query.Limit,
            total > query.Offset + query.Limit));
    }
}
