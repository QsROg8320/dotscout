namespace DotScout.Domain.Entities;

public record SymbolContext(
    string Symbol,
    string Kind,
    string Signature,
    string SourceText,
    int StartLine,
    int EndLine,
    IReadOnlyList<ContextDependency> Dependencies);

public record ContextDependency(
    string Name,
    string FullName,
    string Kind,
    string Signature,
    string? File,
    int? Line,
    bool IsExternal);
