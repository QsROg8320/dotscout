using DotScout.Domain.Enums;

namespace DotScout.Domain.Entities;

public record SymbolDefinition(
    string FullName,
    SymbolKind Kind,
    string? File,
    int? Line,
    string? Context,
    bool IsExternal,
    string? Assembly,
    string? DecompiledSignature,
    string? XmlDoc,
    string? Source = null);   // full decompiled C# source
