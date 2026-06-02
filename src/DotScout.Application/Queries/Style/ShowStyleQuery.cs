using DotScout.Application.Common;
using DotScout.Domain.Entities;
using DotScout.Domain.Ports;
using DotScout.Domain.ValueObjects;
using FluentResults;
using FluentValidation;
using LiteBus.Queries.Abstractions;

namespace DotScout.Application.Queries.Style;

public sealed record ShowStyleQuery(string File) : IQuery<Result<StyleConfig>>;

public sealed class ShowStyleQueryValidator : AbstractValidator<ShowStyleQuery>
{
    public ShowStyleQueryValidator() => RuleFor(x => x.File).NotEmpty();
}

public sealed class ShowStyleQueryHandler : IQueryHandler<ShowStyleQuery, Result<StyleConfig>>
{
    private readonly IStyleAnalyzer _analyzer;
    public ShowStyleQueryHandler(IStyleAnalyzer analyzer) => _analyzer = analyzer;

    public async Task<Result<StyleConfig>> HandleAsync(ShowStyleQuery query, CancellationToken ct)
    {
        var filePath = PathHelper.Resolve(query.File);

        if (!System.IO.File.Exists(filePath))
            return Result.Fail(new AppError("FILE_NOT_FOUND", $"File not found: {filePath}"));

        var config = await _analyzer.ShowAsync(new FilePath(filePath), ct);
        return Result.Ok(config);
    }
}
