using DotScout.Application.Common;
using DotScout.Domain.Ports;
using DotScout.Domain.ValueObjects;
using FluentResults;
using LiteBus.Queries.Abstractions;

namespace DotScout.Application.Queries.Inspect;

public sealed record CallersQuery(
    string File,
    int Line,
    string Symbol,
    int Limit = 50,
    int Offset = 0) : IQuery<Result<CallersResult>>;

public sealed record CallersResult(
    string Symbol,
    IReadOnlyList<CallerDto> Callers,
    int Total,
    int Offset,
    int Limit,
    bool HasMore);

public sealed record CallerDto(
    string File,
    int Line,
    string ContainingMethod,
    string Context);

public sealed class CallersQueryHandler : IQueryHandler<CallersQuery, Result<CallersResult>>
{
    private readonly ISymbolRepository _symbols;
    private readonly IWorkspaceProvider _workspace;

    public CallersQueryHandler(ISymbolRepository symbols, IWorkspaceProvider workspace)
    {
        _symbols = symbols;
        _workspace = workspace;
    }

    public async Task<Result<CallersResult>> HandleAsync(CallersQuery query, CancellationToken ct)
    {
        await _workspace.EnsureLoadedAsync(ct);

        var pagination = new Pagination(query.Offset, Math.Clamp(query.Limit, 1, 500));
        var callers = await _symbols.FindCallersAsync(new FilePath(query.File), query.Line, new SymbolName(query.Symbol), pagination, ct);

        var dtos = callers.Select(c => new CallerDto(
            c.File.Value,
            c.Location.From.Value,
            c.Name.Value,
            c.ContainingType.Value
        )).ToList();

        return Result.Ok(new CallersResult(
            query.Symbol,
            dtos,
            dtos.Count,
            query.Offset,
            query.Limit,
            dtos.Count >= query.Limit));
    }
}
