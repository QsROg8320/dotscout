using DotScout.Application.Common;
using DotScout.Domain.Entities;
using DotScout.Domain.Ports;
using DotScout.Domain.ValueObjects;
using FluentResults;
using LiteBus.Queries.Abstractions;

namespace DotScout.Application.Queries.Inspect;

public sealed record InheritanceQuery(
    string TypeName) : IQuery<Result<InheritanceChain>>;

public sealed class InheritanceQueryHandler : IQueryHandler<InheritanceQuery, Result<InheritanceChain>>
{
    private readonly ISymbolRepository _symbols;
    private readonly IWorkspaceProvider _workspace;

    public InheritanceQueryHandler(ISymbolRepository symbols, IWorkspaceProvider workspace)
    {
        _symbols = symbols;
        _workspace = workspace;
    }

    public async Task<Result<InheritanceChain>> HandleAsync(InheritanceQuery query, CancellationToken ct)
    {
        await _workspace.EnsureLoadedAsync(ct);

        var chain = await _symbols.GetInheritanceAsync(new TypeFullName(query.TypeName), ct);

        return Result.Ok(chain);
    }
}
