using DotScout.Domain.Enums;

namespace DotScout.Domain.Entities;

public record StyleViolation(
    string RuleId,
    string Category,
    string Message,
    string File,
    int Line,
    int Column,
    DiagnosticSeverity Severity,
    string? SuggestedFix);
