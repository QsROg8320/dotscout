using DotScout.Domain.Enums;

namespace DotScout.Domain.Entities;

public record DependencyInfo(
    string TypeName,
    string File,
    IReadOnlyList<DependencyRef> Uses,
    IReadOnlyList<DependencyRef> UsedBy,
    int AfferentCoupling,
    int EfferentCoupling,
    double Instability);

public record DependencyRef(
    string Name,
    string FullName,
    SymbolKind Kind,
    string? File,
    bool IsExternal,
    string Relation);  // "field" | "return-type" | "parameter"
