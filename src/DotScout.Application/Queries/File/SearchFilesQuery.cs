using DotScout.Application.Common;
using DotScout.Domain.Entities;
using DotScout.Domain.Ports;
using FluentResults;
using FluentValidation;
using LiteBus.Queries.Abstractions;

namespace DotScout.Application.Queries.File;

public sealed record SearchFilesQuery(
    string RootDir,
    string Pattern,
    bool UseRegex = false,
    string? FileGlob = null,
    int Offset = 0,
    int Limit = 50) : IQuery<Result<SearchFilesResult>>;

public sealed record SearchFilesResult(
    string Pattern,
    IReadOnlyList<FileSearchMatch> Matches,
    int Total,
    int Offset,
    int Limit,
    bool HasMore,
    int? NextOffset);

public sealed class SearchFilesQueryValidator : AbstractValidator<SearchFilesQuery>
{
    public SearchFilesQueryValidator()
    {
        RuleFor(x => x.Pattern).NotEmpty();
        RuleFor(x => x.RootDir).NotEmpty();
    }
}

public sealed class SearchFilesQueryHandler : IQueryHandler<SearchFilesQuery, Result<SearchFilesResult>>
{
    private readonly IFileRepository _files;
    public SearchFilesQueryHandler(IFileRepository files) => _files = files;

    public async Task<Result<SearchFilesResult>> HandleAsync(SearchFilesQuery query, CancellationToken ct)
    {
        var (matches, total) = await _files.SearchAsync(
            query.RootDir, query.Pattern, query.UseRegex,
            query.FileGlob ?? "**/*.cs", query.Offset, query.Limit, ct);

        bool hasMore = total > query.Offset + query.Limit;
        return Result.Ok(new SearchFilesResult(
            query.Pattern, matches, total,
            query.Offset, query.Limit, hasMore,
            hasMore ? query.Offset + query.Limit : null));
    }
}
