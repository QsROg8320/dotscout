namespace DotScout.Domain.Entities;

public record FileSearchMatch(string File, int Line, int Column, string Context);
