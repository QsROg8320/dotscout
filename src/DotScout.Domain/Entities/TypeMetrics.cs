using DotScout.Domain.Enums;

namespace DotScout.Domain.Entities;

public record TypeMetrics(
    string Name,
    SymbolKind Kind,
    string File,
    int Line,
    int LinesOfCode,
    int CyclomaticComplexity,
    int MaintainabilityIndex,
    string Rating);   // "Good" | "Moderate" | "Poor"
