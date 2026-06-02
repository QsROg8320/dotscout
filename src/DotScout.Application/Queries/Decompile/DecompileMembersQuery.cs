using DotScout.Application.Common;
using DotScout.Domain.Entities;
using DotScout.Domain.Ports;
using DotScout.Domain.ValueObjects;
using FluentResults;
using FluentValidation;
using LiteBus.Queries.Abstractions;

namespace DotScout.Application.Queries.Decompile;

public sealed record DecompileMembersQuery(
    string TypeName,
    string? Filter = null,
    string? Assembly = null,
    int Offset = 0,
    int Limit = 100) : IQuery<Result<DecompileMembersResult>>;

public sealed record DecompileMembersResult(
    string TypeName,
    IReadOnlyList<SymbolHover> Members,
    int Total,
    int Offset,
    int Limit,
    bool HasMore);

public sealed class DecompileMembersQueryValidator : AbstractValidator<DecompileMembersQuery>
{
    public DecompileMembersQueryValidator() => RuleFor(x => x.TypeName).NotEmpty();
}

public sealed class DecompileMembersQueryHandler
    : IQueryHandler<DecompileMembersQuery, Result<DecompileMembersResult>>
{
    private readonly IDecompilerService _decompiler;
    private readonly IWorkspaceProvider _workspace;

    public DecompileMembersQueryHandler(IDecompilerService decompiler, IWorkspaceProvider workspace)
    {
        _decompiler = decompiler;
        _workspace = workspace;
    }

    public async Task<Result<DecompileMembersResult>> HandleAsync(
        DecompileMembersQuery query, CancellationToken ct)
    {
        await _workspace.EnsureLoadedAsync(ct);

        // Verify the type exists before listing members
        var typeDef = await _decompiler.FindTypeAsync(query.TypeName, query.Assembly, ct);
        if (typeDef is null)
            return Result.Fail(DiagnosticsHelper.ILSpyNotFound());

        var pagination = new Pagination(query.Offset, query.Limit);
        var members = await _decompiler.GetMembersAsync(
            query.TypeName, query.Filter, query.Assembly, pagination, ct);

        return Result.Ok(new DecompileMembersResult(
            query.TypeName, members,
            Total: members.Count + query.Offset,
            query.Offset, query.Limit,
            HasMore: members.Count == query.Limit));
    }
}
