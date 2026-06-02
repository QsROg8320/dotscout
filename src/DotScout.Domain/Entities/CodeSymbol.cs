using DotScout.Domain.Enums;
using DotScout.Domain.ValueObjects;

namespace DotScout.Domain.Entities;

public record CodeSymbol(
    SymbolName Name,
    TypeFullName ContainingType,
    SymbolKind Kind,
    SymbolScope Scope,
    FilePath File,
    LineRange Location)
{
    public string? Signature { get; init; }
}
