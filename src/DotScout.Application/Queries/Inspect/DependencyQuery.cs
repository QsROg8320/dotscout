using DotScout.Application.Common;
using DotScout.Domain.Entities;
using DotScout.Domain.Ports;
using DotScout.Domain.ValueObjects;
using FluentResults;
using FluentValidation;
using LiteBus.Queries.Abstractions;

namespace DotScout.Application.Queries.Inspect;

public sealed record DependencyQuery(string TypeName) : IQuery<Result<DependencyInfo>>;

public sealed class DependencyQueryValidator : AbstractValidator<DependencyQuery>
{
    public DependencyQueryValidator() => RuleFor(x => x.TypeName).NotEmpty();
}

public sealed class DependencyQueryHandler : IQueryHandler<DependencyQuery, Result<DependencyInfo>>
{
    private readonly ISymbolRepository _symbols;
    private readonly IWorkspaceProvider _workspace;

    public DependencyQueryHandler(ISymbolRepository symbols, IWorkspaceProvider workspace)
    {
        _symbols = symbols;
        _workspace = workspace;
    }

    public async Task<Result<DependencyInfo>> HandleAsync(DependencyQuery query, CancellationToken ct)
    {
        await _workspace.EnsureLoadedAsync(ct);
        var result = await _symbols.GetDependencyAsync(new TypeFullName(query.TypeName), ct);
        return Result.Ok(result);
    }
}
