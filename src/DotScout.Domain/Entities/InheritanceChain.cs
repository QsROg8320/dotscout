namespace DotScout.Domain.Entities;

public record InheritanceChain(
    string TypeName,
    IReadOnlyList<TypeReference> BaseChain,
    IReadOnlyList<TypeReference> Interfaces,
    IReadOnlyList<TypeReference> DerivedTypesInProject);

public record TypeReference(string Name, string FullName, string? File, int? Line, bool IsExternal, string? Assembly);
