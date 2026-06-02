using DotScout.Domain.Entities;
using DotScout.Domain.Ports;
using FluentResults;
using LiteBus.Queries.Abstractions;

namespace DotScout.Application.Queries.Inspect;

public sealed record SolutionStructureQuery : IQuery<Result<SolutionStructure>>;

public sealed class SolutionStructureQueryHandler
    : IQueryHandler<SolutionStructureQuery, Result<SolutionStructure>>
{
    private readonly IWorkspaceProvider _workspace;

    public SolutionStructureQueryHandler(IWorkspaceProvider workspace)
        => _workspace = workspace;

    public async Task<Result<SolutionStructure>> HandleAsync(SolutionStructureQuery query, CancellationToken ct)
    {
        await _workspace.EnsureLoadedAsync(ct);
        var structure = await _workspace.GetSolutionStructureAsync(ct);
        return Result.Ok(structure);
    }
}
