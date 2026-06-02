namespace DotScout.Domain.Entities;

public record SymbolSource(
    string Source,
    string Signature,
    string Kind,
    int StartLine,
    int EndLine);
