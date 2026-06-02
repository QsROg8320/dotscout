using DotScout.Application.Common;
using DotScout.Domain.Entities;
using DotScout.Domain.Enums;
using DotScout.Domain.Ports;
using FluentResults;
using LiteBus.Queries.Abstractions;

namespace DotScout.Application.Queries.Check;

public sealed record CompileCheckQuery(
    string? File = null,
    DiagnosticSeverity MinSeverity = DiagnosticSeverity.Warning,
    int Offset = 0,
    int Limit = 50) : IQuery<Result<CompileCheckResult>>;

public sealed record CompileCheckResult(
    string? File,
    IReadOnlyList<CompileDiagnostic> Diagnostics,
    int ErrorCount,
    int WarningCount,
    int Total,
    int Offset,
    int Limit,
    bool HasMore);

public sealed class CompileCheckQueryHandler : IQueryHandler<CompileCheckQuery, Result<CompileCheckResult>>
{
    private readonly ICompileChecker _checker;
    private readonly IWorkspaceProvider _workspace;
    public CompileCheckQueryHandler(ICompileChecker checker, IWorkspaceProvider workspace)
    {
        _checker = checker;
        _workspace = workspace;
    }

    public async Task<Result<CompileCheckResult>> HandleAsync(CompileCheckQuery query, CancellationToken ct)
    {
        await _workspace.EnsureLoadedAsync(ct);

        IReadOnlyList<CompileDiagnostic> all;
        if (query.File != null)
        {
            var content = await System.IO.File.ReadAllTextAsync(query.File, ct);
            all = await _checker.CheckFileAsync(new(query.File), content, ct);
        }
        else
        {
            all = await _checker.CheckProjectAsync(query.MinSeverity, ct);
        }

        int total = all.Count;
        var page = all.Skip(query.Offset).Take(query.Limit).ToList();

        return Result.Ok(new CompileCheckResult(
            query.File, page,
            all.Count(d => d.Severity == DiagnosticSeverity.Error),
            all.Count(d => d.Severity == DiagnosticSeverity.Warning),
            total, query.Offset, query.Limit,
            total > query.Offset + query.Limit));
    }
}
