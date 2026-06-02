using DotScout.Domain.Enums;

namespace DotScout.Domain.Entities;

public record AmbiguousCandidate(string Signature, int StartLine, int EndLine);

public record EditResult(
    string File,
    string Symbol,
    bool EditApplied,
    int? ReplacedFrom,
    int? ReplacedTo,
    int? NewFrom,
    int? NewTo,
    string? Diff,
    IReadOnlyList<CompileDiagnostic> CompileErrors,
    IReadOnlyList<CompileDiagnostic> CompileWarnings,
    IReadOnlyList<AmbiguousCandidate>? Candidates = null)
{
    public static EditResult Failure(string message) =>
        new(File: "", Symbol: "", EditApplied: false,
            ReplacedFrom: null, ReplacedTo: null, NewFrom: null, NewTo: null,
            Diff: null,
            CompileErrors: [new CompileDiagnostic("EDIT_ERROR", message, null, null, null, DiagnosticSeverity.Error)],
            CompileWarnings: []);

    public static EditResult Ambiguous(IReadOnlyList<(string Sig, int Start, int End)> candidates) =>
        new(File: "", Symbol: "", EditApplied: false,
            ReplacedFrom: null, ReplacedTo: null, NewFrom: null, NewTo: null,
            Diff: null,
            CompileErrors: [new CompileDiagnostic("AMBIGUOUS_SYMBOL",
                $"Found {candidates.Count} symbols. Specify --line to disambiguate.",
                null, null, null, DiagnosticSeverity.Error)],
            CompileWarnings: [],
            Candidates: candidates.Select(c => new AmbiguousCandidate(c.Sig, c.Start, c.End)).ToList());
}
