using DotScout.Domain.Entities;
using DotScout.Domain.ValueObjects;

namespace DotScout.Domain.Ports;

public interface IDecompilerService
{
    Task<SymbolDefinition?> FindTypeAsync(string typeName, string? assemblyHint, CancellationToken ct = default);
    Task<IReadOnlyList<SymbolHover>> GetMembersAsync(string typeName, string? filter, string? assemblyHint, Pagination pagination, CancellationToken ct = default);
}
