namespace DotScout.Domain.Entities;

public record StyleFixResult(
    string File,
    bool DryRun,
    IReadOnlyList<StyleFix> Fixes,
    string? Diff,
    IReadOnlyList<CompileDiagnostic> CompileErrors);

public record StyleFix(string RuleId, int Line, string Before, string After);
