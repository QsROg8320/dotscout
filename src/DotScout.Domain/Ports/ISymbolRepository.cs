using DotScout.Domain.Entities;
using DotScout.Domain.Enums;
using DotScout.Domain.ValueObjects;

namespace DotScout.Domain.Ports;

public interface ISymbolRepository
{
    Task<IReadOnlyList<CodeSymbol>> ListAsync(
        FilePath file, SymbolKind? kind, bool includeMembers,
        Pagination pagination, CancellationToken ct = default);

    Task<SymbolSource?> ReadSourceAsync(
        FilePath file, SymbolName name, int? line, CancellationToken ct = default);

    Task<IReadOnlyList<SymbolUsage>> FindUsagesAsync(
        FilePath file, int line, SymbolName symbol,
        Pagination pagination, CancellationToken ct = default);

    Task<ResolvedType?> ResolveTypeAsync(
        FilePath file, int line, SymbolName variable, CancellationToken ct = default);

    Task<SymbolDefinition?> GotoDefinitionAsync(
        FilePath file, int line, SymbolName symbol, CancellationToken ct = default);

    Task<IReadOnlyList<SymbolDefinition>> FindImplementationsAsync(
        FilePath file, int line, SymbolName symbol, CancellationToken ct = default);

    Task<IReadOnlyList<CodeSymbol>> SearchAsync(
        string pattern, SymbolKind? kind, bool useRegex,
        Pagination pagination, bool includePackages = false, CancellationToken ct = default);

    Task<SymbolHover?> HoverAsync(
        FilePath file, int line, SymbolName symbol, CancellationToken ct = default);

    Task<SymbolContext?> GetContextAsync(
        FilePath file, int line, SymbolName symbol, CancellationToken ct = default);

    Task<int> CountReferencesAsync(
        FilePath file, int line, SymbolName symbol, CancellationToken ct = default);

    Task<IReadOnlyList<CodeSymbol>> FindOverridesAsync(
        FilePath file, int line, SymbolName symbol,
        Pagination pagination, CancellationToken ct = default);

    Task<IReadOnlyList<CodeSymbol>> FindCallersAsync(
        FilePath file, int line, SymbolName symbol,
        Pagination pagination, CancellationToken ct = default);

    Task<IReadOnlyList<CodeSymbol>> FindCalleesAsync(
        FilePath file, int line, SymbolName symbol,
        Pagination pagination, CancellationToken ct = default);

    Task<IReadOnlyList<CodeSymbol>> FindImplementorsAsync(
        TypeFullName interfaceName, Pagination pagination, CancellationToken ct = default);

    Task<InheritanceChain> GetInheritanceAsync(
        TypeFullName typeName, CancellationToken ct = default);

    Task<DependencyInfo> GetDependencyAsync(
        TypeFullName typeName, CancellationToken ct = default);

    Task<IReadOnlyList<CodeSymbol>> FindDeadCodeAsync(
        bool includePublic, Pagination pagination, CancellationToken ct = default);

    Task<EditResult> EditSymbolAsync(
        FilePath file, SymbolName name, int? line, string content,
        bool dryRun, bool keepTrivia = true, CancellationToken ct = default);

    Task<ExtractMethodResult> ExtractMethodAsync(
        FilePath file, int fromLine, int toLine, string methodName,
        bool dryRun, CancellationToken ct = default);

    Task<MoveToFileResult> MoveToFileAsync(
        FilePath file, SymbolName symbol, int? line,
        string newFilePath, bool dryRun, CancellationToken ct = default);

    Task<EditResult> ConvertBodyAsync(
        FilePath file, int line, SymbolName symbol, CancellationToken ct = default);

    Task<EditResult> EncapsulateFieldAsync(
        FilePath file, int line, SymbolName symbol, CancellationToken ct = default);
}
