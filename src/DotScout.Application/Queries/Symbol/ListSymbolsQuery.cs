using DotScout.Application.Common;
using DotScout.Domain.Enums;
using DotScout.Domain.Ports;
using DotScout.Domain.ValueObjects;
using FluentResults;
using LiteBus.Queries.Abstractions;

namespace DotScout.Application.Queries.Symbol;

public sealed record ListSymbolsQuery(
    string File,
    string? Kind,
    bool IncludeMembers,
    int Limit = 100,
    int Offset = 0) : IQuery<Result<ListSymbolsResult>>;

public sealed record ListSymbolsResult(
    string File,
    IReadOnlyList<SymbolDto> Symbols,
    int Total,
    int Offset,
    int Limit);

public sealed record SymbolDto(
    string Name,
    string FullName,
    string Kind,
    string Accessibility,
    int StartLine,
    int EndLine,
    IReadOnlyList<MemberDto> Members);

public sealed record MemberDto(
    string Name,
    string Kind,
    string Signature,
    int StartLine,
    int EndLine);

public sealed class ListSymbolsQueryHandler : IQueryHandler<ListSymbolsQuery, Result<ListSymbolsResult>>
{
    private static readonly HashSet<string> TypeKindNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "Class", "Interface", "Enum", "Struct", "Delegate"
    };

    private readonly ISymbolRepository _symbols;
    private readonly IWorkspaceProvider _workspace;

    public ListSymbolsQueryHandler(ISymbolRepository symbols, IWorkspaceProvider workspace)
    {
        _symbols = symbols;
        _workspace = workspace;
    }

    public async Task<Result<ListSymbolsResult>> HandleAsync(ListSymbolsQuery query, CancellationToken ct)
    {
        await _workspace.EnsureLoadedAsync(ct);

        SymbolKind? kind = null;
        if (!string.IsNullOrWhiteSpace(query.Kind))
        {
            if (!Enum.TryParse<SymbolKind>(query.Kind, true, out var k))
                return Result.Fail(new AppError("INVALID_KIND", $"Unknown symbol kind: {query.Kind}"));
            kind = k;
        }

        var pagination = new Pagination(query.Offset, Math.Clamp(query.Limit, 1, 500));
        IReadOnlyList<SymbolDto> dtos;
        try
        {
            var symbols = await _symbols.ListAsync(new FilePath(query.File), kind, query.IncludeMembers, pagination, ct);

            if (!query.IncludeMembers)
            {
                dtos = symbols.Select(s => new SymbolDto(
                    s.Name.Value,
                    string.IsNullOrEmpty(s.ContainingType.Value) ? s.Name.Value : $"{s.ContainingType.Value}.{s.Name.Value}",
                    s.Kind.ToString(),
                    s.Scope.ToString(),
                    s.Location.From.Value,
                    s.Location.To.Value,
                    []
                )).ToList();
            }
            else
            {
                // Group flat list: types at top level, members nested under parent
                var typeList = new List<(SymbolDto Dto, string FullTypeName)>();
                var membersByType = new Dictionary<string, List<MemberDto>>(StringComparer.Ordinal);

                foreach (var s in symbols)
                {
                    bool isType = TypeKindNames.Contains(s.Kind.ToString());
                    if (isType)
                    {
                        var fullName = string.IsNullOrEmpty(s.ContainingType.Value)
                            ? s.Name.Value
                            : $"{s.ContainingType.Value}.{s.Name.Value}";
                        var dto = new SymbolDto(
                            s.Name.Value,
                            fullName,
                            s.Kind.ToString(),
                            s.Scope.ToString(),
                            s.Location.From.Value,
                            s.Location.To.Value,
                            []);
                        typeList.Add((dto, fullName));
                        membersByType[fullName] = [];
                    }
                    else
                    {
                        // member — ContainingType is the fully qualified type name
                        var parentKey = s.ContainingType.Value;
                        if (!membersByType.TryGetValue(parentKey, out var list))
                        {
                            list = [];
                            membersByType[parentKey] = list;
                        }
                        list.Add(new MemberDto(
                            s.Name.Value,
                            s.Kind.ToString(),
                            s.Signature ?? s.Name.Value,
                            s.Location.From.Value,
                            s.Location.To.Value));
                    }
                }

                dtos = typeList.Select(t => t.Dto with
                {
                    Members = membersByType.TryGetValue(t.FullTypeName, out var members)
                        ? members
                        : []
                }).ToList();
            }
        }
        catch (FileNotFoundException ex)
        {
            return Result.Fail(new AppError("FILE_NOT_FOUND", ex.Message));
        }

        return Result.Ok(new ListSymbolsResult(query.File, dtos, dtos.Count, query.Offset, query.Limit));
    }
}
