using DotScout.Domain.Enums;

namespace DotScout.Domain.Entities;

public record ResolvedType(
    string ShortName,
    string FullName,
    SymbolKind Kind,
    bool IsNullable,
    string? File,
    int? Line,
    string? Assembly,
    bool IsExternal);
