namespace DotScout.Domain.Entities;

public record MoveToFileResult(
    string OriginalFile,
    string NewFile,
    bool Applied,
    string? Diff = null);
