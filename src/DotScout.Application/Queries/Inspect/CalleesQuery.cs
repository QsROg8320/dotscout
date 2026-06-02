using DotScout.Application.Common;
using DotScout.Domain.Ports;
using DotScout.Domain.ValueObjects;
using FluentResults;
using LiteBus.Queries.Abstractions;

namespace DotScout.Application.Queries.Inspect;

public sealed record CalleesQuery(
    string File,
    int Line,
    string Symbol,
    int Limit = 50,
    int Offset = 0) : IQuery<Result<CalleesResult>>;

public sealed record CalleesResult(
    string Symbol,
    IReadOnlyList<CalleeDto> Callees,
    int Total,
    int Offset,
    int Limit,
    bool HasMore);

public sealed record CalleeDto(
    string Name,
    string FullName,
    string Kind,
    string File,
    int Line);

public sealed class CalleesQueryHandler : IQueryHandler<CalleesQuery, Result<CalleesResult>>
{
    private readonly ISymbolRepository _symbols;
    private readonly IWorkspaceProvider _workspace;

    public CalleesQueryHandler(ISymbolRepository symbols, IWorkspaceProvider workspace)
    {
        _symbols = symbols;
        _workspace = workspace;
    }

    public async Task<Result<CalleesResult>> HandleAsync(CalleesQuery query, CancellationToken ct)
    {
        await _workspace.EnsureLoadedAsync(ct);

        var pagination = new Pagination(query.Offset, Math.Clamp(query.Limit, 1, 500));
        var callees = await _symbols.FindCalleesAsync(new FilePath(query.File), query.Line, new SymbolName(query.Symbol), pagination, ct);

        var dtos = callees.Select(c => new CalleeDto(
            c.Name.Value,
            string.IsNullOrEmpty(c.ContainingType.Value) ? c.Name.Value : $"{c.ContainingType.Value}.{c.Name.Value}",
            c.Kind.ToString(),
            c.File.Value,
            c.Location.From.Value
        )).ToList();

        return Result.Ok(new CalleesResult(
            query.Symbol,
            dtos,
            dtos.Count,
            query.Offset,
            query.Limit,
            dtos.Count >= query.Limit));
    }
}
