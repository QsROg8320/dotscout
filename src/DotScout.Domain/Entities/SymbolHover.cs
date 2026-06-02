using DotScout.Domain.Enums;

namespace DotScout.Domain.Entities;

public record SymbolHover(
    string Name,
    string FullName,
    SymbolKind Kind,
    string Signature,
    string Accessibility,
    bool IsAsync,
    bool IsVirtual,
    string ReturnType,
    IReadOnlyList<ParameterInfo> Parameters,
    XmlDocumentation? XmlDoc,
    string? File,
    int? Line,
    bool IsExternal,
    string? Assembly);

public record ParameterInfo(string Name, string Type, bool HasDefault = false);
public record XmlDocumentation(string? Summary, IReadOnlyList<ParamDoc> Params, string? Returns);
public record ParamDoc(string Name, string Description);
