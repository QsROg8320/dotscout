using DotScout.Application.Common;
using DotScout.Domain.Ports;
using DotScout.Domain.ValueObjects;
using FluentResults;
using LiteBus.Queries.Abstractions;

namespace DotScout.Application.Queries.Inspect;

public sealed record ImplementorsQuery(
    string InterfaceName,
    int Limit = 50,
    int Offset = 0) : IQuery<Result<ImplementorsResult>>;

public sealed record ImplementorsResult(
    string Interface,
    IReadOnlyList<ImplementorDto> Implementations,
    int Total,
    int Offset,
    int Limit,
    bool HasMore);

public sealed record ImplementorDto(
    string Name,
    string FullName,
    string Kind,
    string File,
    int Line);

public sealed class ImplementorsQueryHandler : IQueryHandler<ImplementorsQuery, Result<ImplementorsResult>>
{
    private readonly ISymbolRepository _symbols;
    private readonly IWorkspaceProvider _workspace;

    public ImplementorsQueryHandler(ISymbolRepository symbols, IWorkspaceProvider workspace)
    {
        _symbols = symbols;
        _workspace = workspace;
    }

    public async Task<Result<ImplementorsResult>> HandleAsync(ImplementorsQuery query, CancellationToken ct)
    {
        await _workspace.EnsureLoadedAsync(ct);

        var pagination = new Pagination(query.Offset, Math.Clamp(query.Limit, 1, 500));
        var implementors = await _symbols.FindImplementorsAsync(new TypeFullName(query.InterfaceName), pagination, ct);

        var dtos = implementors.Select(i => new ImplementorDto(
            i.Name.Value,
            string.IsNullOrEmpty(i.ContainingType.Value) ? i.Name.Value : $"{i.ContainingType.Value}.{i.Name.Value}",
            i.Kind.ToString(),
            i.File.Value,
            i.Location.From.Value
        )).ToList();

        return Result.Ok(new ImplementorsResult(
            query.InterfaceName,
            dtos,
            dtos.Count,
            query.Offset,
            query.Limit,
            dtos.Count >= query.Limit));
    }
}
