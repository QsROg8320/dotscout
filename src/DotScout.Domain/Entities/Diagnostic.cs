using DotScout.Domain.Enums;

namespace DotScout.Domain.Entities;

// Kept for backwards compatibility; prefer CompileDiagnostic for new code.
public record Diagnostic(
    string Code,
    string Message,
    string? File,
    int? Line,
    int? Column,
    DiagnosticSeverity Severity);
