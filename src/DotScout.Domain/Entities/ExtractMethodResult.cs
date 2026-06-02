namespace DotScout.Domain.Entities;

public record ExtractMethodResult(
    string File,
    bool DryRun,
    bool EditApplied,
    ExtractedMethod? ExtractedMethod,
    CallSiteReplacement? CallSiteReplacement,
    string? Diff,
    IReadOnlyList<CompileDiagnostic> CompileErrors);

public record ExtractedMethod(
    string Name,
    string Signature,
    int InsertedAtLine,
    string GeneratedCode);

public record CallSiteReplacement(
    int Line,
    string Before,
    string After);
