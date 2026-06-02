using DotScout.Domain.Enums;

namespace DotScout.Domain.Entities;

public record CompileDiagnostic(
    string Code,
    string Message,
    string? File,
    int? Line,
    int? Column,
    DiagnosticSeverity Severity);
