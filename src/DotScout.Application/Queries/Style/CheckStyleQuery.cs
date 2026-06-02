using DotScout.Application.Common;
using DotScout.Domain.Entities;
using DotScout.Domain.Enums;
using DotScout.Domain.Ports;
using DotScout.Domain.ValueObjects;
using FluentResults;
using LiteBus.Queries.Abstractions;

namespace DotScout.Application.Queries.Style;

public sealed record CheckStyleQuery(
    string? File = null,
    DiagnosticSeverity MinSeverity = DiagnosticSeverity.Warning,
    int Offset = 0,
    int Limit = 50) : IQuery<Result<CheckStyleResult>>;

public sealed record CheckStyleResult(
    string? File,
    IReadOnlyList<StyleViolation> Violations,
    int Total,
    int Offset,
    int Limit,
    bool HasMore,
    int ScannedFiles,
    IReadOnlyList<QueryWarning>? QueryWarnings = null);

public sealed class CheckStyleQueryHandler : IQueryHandler<CheckStyleQuery, Result<CheckStyleResult>>
{
    private readonly IStyleAnalyzer _analyzer;
    private readonly IWorkspaceProvider _workspace;

    public CheckStyleQueryHandler(IStyleAnalyzer analyzer, IWorkspaceProvider workspace)
    {
        _analyzer = analyzer;
        _workspace = workspace;
    }

    public async Task<Result<CheckStyleResult>> HandleAsync(CheckStyleQuery query, CancellationToken ct)
    {
        await _workspace.EnsureLoadedAsync(ct);
        FilePath? filePath = query.File != null ? new FilePath(query.File) : null;

        var violations = await _analyzer.CheckAsync(filePath, query.MinSeverity,
            new Pagination(query.Offset, query.Limit), ct);

        // Collect warnings about missing tooling
        var warnings = new List<QueryWarning>();
        if (!_analyzer.LastCheckFoundEditorConfig)
            warnings.Add(DiagnosticsHelper.EditorConfigNotFound());
        if (!_analyzer.LastCheckFoundAnalyzers)
            warnings.Add(DiagnosticsHelper.AnalyzersNotFound());

        return Result.Ok(new CheckStyleResult(
            query.File, violations,
            Total: violations.Count + query.Offset, // approximate
            query.Offset, query.Limit,
            HasMore: violations.Count == query.Limit,
            ScannedFiles: 1,
            QueryWarnings: warnings.Count > 0 ? warnings : null));
    }
}
