using DotScout.Domain.ValueObjects;

namespace DotScout.Domain.Entities;

public record SymbolUsage(
    SymbolName Symbol,
    FilePath File,
    LineNumber Line,
    string Context);
