using DotScout.Domain.Entities;
using DotScout.Domain.Enums;
using DotScout.Domain.Ports;
using DotScout.Domain.ValueObjects;
using DotScout.Infrastructure.Roslyn;
using ICSharpCode.Decompiler;
using ICSharpCode.Decompiler.CSharp;
using ICSharpCode.Decompiler.TypeSystem;

using ILSpyAccessibility = ICSharpCode.Decompiler.TypeSystem.Accessibility;
using ILSpyTypeKind = ICSharpCode.Decompiler.TypeSystem.TypeKind;
using DomainSymbolKind = DotScout.Domain.Enums.SymbolKind;

namespace DotScout.Infrastructure.ILSpy;

internal sealed class ILSpyDecompilerService : IDecompilerService
{
    private readonly RoslynWorkspaceProvider _workspace;
    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, CSharpDecompiler> _cache = new();

    public ILSpyDecompilerService(RoslynWorkspaceProvider workspace)
        => _workspace = workspace;

    public async Task<SymbolDefinition?> FindTypeAsync(
        string typeName, string? assemblyHint, CancellationToken ct = default)
    {
        var assemblyPaths = await GetAssemblyPathsAsync(assemblyHint, ct);

        foreach (var path in assemblyPaths)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                var decompiler = CreateDecompiler(path);
                var type = FindType(decompiler, typeName);
                if (type is null) continue;

                var source = DecompileTypeDeclaration(decompiler, type);
                var xmlDoc = type.GetAttributes()
                    .FirstOrDefault(a => a.AttributeType.Name == "ObsoleteAttribute") != null
                    ? "Obsolete" : null;

                // Full decompiled source
                string? fullSource = null;
                try
                {
                    fullSource = decompiler.DecompileTypeAsString(new FullTypeName(type.FullName));
                }
                catch { /* optional field */ }

                return new SymbolDefinition(
                    FullName: type.FullName,
                    Kind: MapKind(type),
                    File: null,
                    Line: null,
                    Context: type.Name,
                    IsExternal: true,
                    Assembly: System.IO.Path.GetFileNameWithoutExtension(path),
                    DecompiledSignature: source,
                    XmlDoc: xmlDoc,
                    Source: fullSource);
            }
            catch { /* try next assembly */ }
        }

        return null;
    }

    public async Task<IReadOnlyList<SymbolHover>> GetMembersAsync(
        string typeName, string? filter, string? assemblyHint,
        Pagination pagination, CancellationToken ct = default)
    {
        var assemblyPaths = await GetAssemblyPathsAsync(assemblyHint, ct);
        System.Text.RegularExpressions.Regex? filterRegex = null;
        if (!string.IsNullOrWhiteSpace(filter))
            filterRegex = new System.Text.RegularExpressions.Regex(
                filter, System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        foreach (var path in assemblyPaths)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                var decompiler = CreateDecompiler(path);
                var type = FindType(decompiler, typeName);
                if (type is null) continue;

                var members = new List<SymbolHover>();
                var assemblyName = System.IO.Path.GetFileNameWithoutExtension(path);

                foreach (var method in type.Methods
                    .Where(m => m.Accessibility == ILSpyAccessibility.Public && !m.IsConstructor))
                {
                    if (filterRegex != null && !filterRegex.IsMatch(method.Name)) continue;
                    var sig = BuildMethodSignature(method);
                    members.Add(new SymbolHover(
                        Name: method.Name,
                        FullName: $"{type.FullName}.{method.Name}",
                        Kind: DomainSymbolKind.Method,
                        Signature: sig,
                        Accessibility: "Public",
                        IsAsync: false,
                        IsVirtual: method.IsVirtual,
                        ReturnType: method.ReturnType.Name,
                        Parameters: method.Parameters
                            .Select(p => new ParameterInfo(p.Name, p.Type.Name))
                            .ToList(),
                        XmlDoc: null,
                        File: null,
                        Line: null,
                        IsExternal: true,
                        Assembly: assemblyName));
                }

                foreach (var prop in type.Properties
                    .Where(p => p.Accessibility == ILSpyAccessibility.Public))
                {
                    if (filterRegex != null && !filterRegex.IsMatch(prop.Name)) continue;
                    members.Add(new SymbolHover(
                        Name: prop.Name,
                        FullName: $"{type.FullName}.{prop.Name}",
                        Kind: DomainSymbolKind.Property,
                        Signature: $"public {prop.ReturnType.Name} {prop.Name} {{ get; }}",
                        Accessibility: "Public",
                        IsAsync: false,
                        IsVirtual: false,
                        ReturnType: prop.ReturnType.Name,
                        Parameters: [],
                        XmlDoc: null,
                        File: null,
                        Line: null,
                        IsExternal: true,
                        Assembly: assemblyName));
                }

                return members.Skip(pagination.Offset).Take(pagination.Limit).ToList();
            }
            catch { /* try next assembly */ }
        }

        return [];
    }

    private async Task<IReadOnlyList<string>> GetAssemblyPathsAsync(
        string? hint, CancellationToken ct)
    {
        if (hint != null && System.IO.File.Exists(hint))
            return [hint];

        // Get assembly paths from Roslyn workspace metadata references
        try
        {
            var solution = await _workspace.GetSolutionAsync(ct);
            return solution.Projects
                .SelectMany(p => p.MetadataReferences)
                .OfType<Microsoft.CodeAnalysis.PortableExecutableReference>()
                .Select(r => r.FilePath)
                .Where(p => !string.IsNullOrEmpty(p) && System.IO.File.Exists(p))
                .Distinct()
                .ToList()!;
        }
        catch { return []; }
    }

    private CSharpDecompiler CreateDecompiler(string assemblyPath) =>
        _cache.GetOrAdd(assemblyPath, static path => new CSharpDecompiler(path, new DecompilerSettings
        {
            ThrowOnAssemblyResolveErrors = false,
            RemoveDeadCode = false,
            ShowXmlDocumentation = true
        }));

    private static ITypeDefinition? FindType(CSharpDecompiler decompiler, string typeName)
    {
        // Try exact full name first via FullTypeName
        try
        {
            var fullName = new FullTypeName(typeName);
            var type = decompiler.TypeSystem.FindType(fullName).GetDefinition();
            if (type != null) return type;
        }
        catch { /* typeName may not be a valid FullTypeName — fall through */ }

        // Search by short name or full name across all type definitions
        return decompiler.TypeSystem.GetAllTypeDefinitions()
            .FirstOrDefault(t => t.Name == typeName || t.FullName == typeName);
    }

    private static string DecompileTypeDeclaration(CSharpDecompiler decompiler, ITypeDefinition type)
    {
        try
        {
            return decompiler.DecompileTypeAsString(new FullTypeName(type.FullName));
        }
        catch
        {
            return $"// {type.Kind} {type.FullName}";
        }
    }

    private static string BuildMethodSignature(IMethod method)
    {
        var parms = string.Join(", ", method.Parameters.Select(p => $"{p.Type.Name} {p.Name}"));
        return $"public {method.ReturnType.Name} {method.Name}({parms})";
    }

    private static DomainSymbolKind MapKind(ITypeDefinition type) => type.Kind switch
    {
        ILSpyTypeKind.Class => DomainSymbolKind.Class,
        ILSpyTypeKind.Interface => DomainSymbolKind.Interface,
        ILSpyTypeKind.Enum => DomainSymbolKind.Enum,
        ILSpyTypeKind.Struct => DomainSymbolKind.Struct,
        ILSpyTypeKind.Delegate => DomainSymbolKind.Delegate,
        _ => DomainSymbolKind.Class
    };
}
