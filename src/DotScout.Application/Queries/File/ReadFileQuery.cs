using DotScout.Application.Common;
using DotScout.Domain.Entities;
using DotScout.Domain.Ports;
using DotScout.Domain.ValueObjects;
using FluentResults;
using FluentValidation;
using LiteBus.Queries.Abstractions;

namespace DotScout.Application.Queries.File;

public sealed record ReadFileQuery(
    string FilePath,
    int? From,
    int? To,
    int? Page,
    int? PageSize) : IQuery<Result<ReadFileResult>>;

public sealed record ReadFileResult(
    string File,
    int TotalLines,
    int FromLine,
    int ToLine,
    IReadOnlyList<LineEntry> Lines);

public sealed class ReadFileQueryValidator : AbstractValidator<ReadFileQuery>
{
    public ReadFileQueryValidator()
    {
        RuleFor(x => x.FilePath).NotEmpty();
        RuleFor(x => x.From).GreaterThan(0).When(x => x.From.HasValue);
        RuleFor(x => x.To).GreaterThan(0).When(x => x.To.HasValue);
        RuleFor(x => x.Page).GreaterThan(0).When(x => x.Page.HasValue);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 500).When(x => x.PageSize.HasValue);
    }
}

public sealed class ReadFileQueryHandler : IQueryHandler<ReadFileQuery, Result<ReadFileResult>>
{
    private readonly IFileRepository _files;
    public ReadFileQueryHandler(IFileRepository files) => _files = files;

    public async Task<Result<ReadFileResult>> HandleAsync(ReadFileQuery query, CancellationToken ct)
    {
        var filePath = PathHelper.Resolve(query.FilePath);

        if (!System.IO.File.Exists(filePath))
            return Result.Fail(new AppError("FILE_NOT_FOUND", $"File not found: {filePath}"));

        var totalLines = await _files.GetLineTotalAsync(new FilePath(filePath), ct);

        int from, to;
        if (query.Page.HasValue)
        {
            int size = query.PageSize ?? 50;
            from = (query.Page.Value - 1) * size + 1;
            to   = Math.Min(from + size - 1, totalLines);
        }
        else
        {
            from = query.From ?? 1;
            to   = query.To   ?? totalLines;
        }

        from = Math.Max(1, Math.Min(from, totalLines));
        to   = Math.Max(from, Math.Min(to, totalLines));

        var lines = await _files.ReadLinesAsync(new FilePath(filePath), from, to, ct);

        return Result.Ok(new ReadFileResult(filePath, totalLines, from, to, lines));
    }
}
