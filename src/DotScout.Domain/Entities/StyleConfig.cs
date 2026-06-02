using DotScout.Domain.Enums;

namespace DotScout.Domain.Entities;

public record StyleConfig(
    string? EditorConfigPath,
    bool EditorConfigFound,
    IReadOnlyList<StyleRule> Rules);

public record StyleRule(string RuleId, string Category, string Description, DiagnosticSeverity Severity, string Config);
