using DotScout.Application.Common;
using DotScout.Domain.Entities;
using DotScout.Domain.Ports;
using FluentResults;
using LiteBus.Queries.Abstractions;

namespace DotScout.Application.Queries.Inspect;

public sealed record ProjectInfoQuery(string? ProjectFile = null) : IQuery<Result<ProjectInfo>>;

public sealed class ProjectInfoQueryHandler : IQueryHandler<ProjectInfoQuery, Result<ProjectInfo>>
{
    private readonly IWorkspaceProvider _workspace;

    public ProjectInfoQueryHandler(IWorkspaceProvider workspace)
        => _workspace = workspace;

    public async Task<Result<ProjectInfo>> HandleAsync(ProjectInfoQuery query, CancellationToken ct)
    {
        await _workspace.EnsureLoadedAsync(ct);
        var info = await _workspace.GetProjectInfoAsync(query.ProjectFile, ct);
        return Result.Ok(info);
    }
}
