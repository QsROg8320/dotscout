using DotScout.Domain.Entities;
using DotScout.Domain.Ports;
using DotScout.Domain.ValueObjects;
using ICSharpCode.Decompiler;
using ICSharpCode.Decompiler.CSharp;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.FindSymbols;
using Microsoft.CodeAnalysis.Formatting;
using DomainSymbolKind = DotScout.Domain.Enums.SymbolKind;
using DomainSeverity = DotScout.Domain.Enums.DiagnosticSeverity;
using ILSpyAccessibility = ICSharpCode.Decompiler.TypeSystem.Accessibility;
using ILSpyLanguageVersion = ICSharpCode.Decompiler.CSharp.LanguageVersion;
using ILSpyTypeKind = ICSharpCode.Decompiler.TypeSystem.TypeKind;
using RoslynLanguageVersion = Microsoft.CodeAnalysis.CSharp.LanguageVersion;
using SymbolScope = DotScout.Domain.Enums.SymbolScope;

namespace DotScout.Infrastructure.Roslyn;

internal sealed class RoslynSymbolRepository : ISymbolRepository
{
    private readonly RoslynWorkspaceProvider _workspace;

    public RoslynSymbolRepository(RoslynWorkspaceProvider workspace)
        => _workspace = workspace;

    // ── ListAsync ──────────────────────────────────────────────────────────────
    public async Task<IReadOnlyList<CodeSymbol>> ListAsync(
        FilePath file, DomainSymbolKind? kind, bool includeMembers,
        Pagination pagination, CancellationToken ct = default)
    {
        // Try workspace first; if the file lives on disk outside the workspace,
        // fall back to standalone syntax-only parsing so the correct file is read.
        var document = await TryGetDocumentAsync(file, ct);

        SyntaxNode? root;
        SemanticModel? semanticModel = null;
        string filePath;

        if (document != null)
        {
            root = await document.GetSyntaxRootAsync(ct);
            semanticModel = await document.GetSemanticModelAsync(ct);
            filePath = document.FilePath ?? file.Value;
        }
        else if (File.Exists(file.Value))
        {
            var source = await File.ReadAllTextAsync(file.Value, ct);
            var tree = CSharpSyntaxTree.ParseText(source, path: file.Value, cancellationToken: ct);
            root = await tree.GetRootAsync(ct);
            filePath = file.Value;
        }
        else
        {
            throw new FileNotFoundException($"File not found: {file.Value}");
        }

        if (root is null) return [];

        var results = new List<CodeSymbol>();

        var typeNodes = root.DescendantNodes()
            .OfType<BaseTypeDeclarationSyntax>()
            .Where(n => n.Parent is CompilationUnitSyntax
                            or NamespaceDeclarationSyntax
                            or FileScopedNamespaceDeclarationSyntax)
            .ToList();

        foreach (var typeNode in typeNodes)
        {
            var typeSymbol = semanticModel?.GetDeclaredSymbol(typeNode, ct) as INamedTypeSymbol;
            var symbolKind = MapTypeKind(typeNode);

            if (kind.HasValue && symbolKind != kind.Value) continue;

            var span = typeNode.GetLocation().GetLineSpan();
            var startLine = Math.Max(1, span.StartLinePosition.Line + 1);
            var endLine   = Math.Max(startLine, span.EndLinePosition.Line + 1);

            string containingType;
            SymbolScope scope;
            if (typeSymbol != null)
            {
                var ns = typeSymbol.ContainingNamespace?.ToDisplayString() ?? "";
                containingType = string.IsNullOrWhiteSpace(ns) ? "global" : ns;
                scope = MapScope(typeSymbol.DeclaredAccessibility);
            }
            else
            {
                var ns = GetNamespaceFromSyntax(typeNode);
                containingType = string.IsNullOrWhiteSpace(ns) ? "global" : ns;
                scope = GetScopeFromSyntax(typeNode);
            }

            var members = new List<CodeSymbol>();
            if (includeMembers && typeSymbol != null)
                members.AddRange(GetMemberSymbols(typeSymbol, filePath));

            results.Add(new CodeSymbol(
                Name: new SymbolName(GetTypeName(typeNode)),
                ContainingType: new TypeFullName(containingType),
                Kind: symbolKind,
                Scope: scope,
                File: new FilePath(filePath),
                Location: new LineRange(
                    new LineNumber(startLine),
                    new LineNumber(endLine))));

            if (includeMembers)
                results.AddRange(members);
        }

        return results
            .Skip(pagination.Offset)
            .Take(pagination.Limit)
            .ToList();
    }

    // ── ReadSourceAsync ────────────────────────────────────────────────────────
    public async Task<SymbolSource?> ReadSourceAsync(
        FilePath file, SymbolName name, int? line, CancellationToken ct = default)
    {
        var document = await GetDocumentAsync(file, ct);
        var semanticModel = await document.GetSemanticModelAsync(ct);
        var root = await document.GetSyntaxRootAsync(ct);
        if (root is null) return null;

        var candidates = FindMemberNodes(root, name.Value);
        if (!candidates.Any()) return null;

        if (candidates.Count > 1)
        {
            var typeDecl = candidates.OfType<BaseTypeDeclarationSyntax>().ToList();
            if (typeDecl.Count == 1) candidates = [typeDecl[0]];
        }

        SyntaxNode? node;
        if (line.HasValue)
            node = candidates.FirstOrDefault(n =>
                n.GetLocation().GetLineSpan().StartLinePosition.Line + 1 == line.Value);
        else if (candidates.Count == 1)
            node = candidates[0];
        else
            return null;

        if (node is null) return null;

        var span = node.GetLocation().GetLineSpan();
        var startLine = Math.Max(1, span.StartLinePosition.Line + 1);
        var endLine = Math.Max(startLine, span.EndLinePosition.Line + 1);

        string signature = name.Value;
        string kind = "Unknown";
        if (semanticModel != null)
        {
            var sym = semanticModel.GetDeclaredSymbol(node, ct);
            if (sym != null)
            {
                signature = sym.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat);
                kind = MapSymbolKind(sym).ToString();
            }
        }

        return new SymbolSource(node.ToFullString().Trim(), signature, kind, startLine, endLine);
    }

    // ── FindUsagesAsync ────────────────────────────────────────────────────────
    public async Task<IReadOnlyList<SymbolUsage>> FindUsagesAsync(
        FilePath file, int line, SymbolName symbol,
        Pagination pagination, CancellationToken ct = default)
    {
        var (_, roslynSymbol) = await ResolveSymbolAtAsync(file, line, symbol.Value, ct);
        if (roslynSymbol is null) return [];

        var solution = await _workspace.GetSolutionAsync(ct);
        var refs = await SymbolFinder.FindReferencesAsync(roslynSymbol, solution, ct);

        var usages = refs
            .SelectMany(r => r.Locations)
            .Select(loc =>
            {
                var span = loc.Location.GetLineSpan();
                var srcLine = span.StartLinePosition.Line;
                var srcText = loc.Document.GetTextAsync(ct).GetAwaiter().GetResult();
                var lineText = srcLine < srcText.Lines.Count
                    ? srcText.Lines[srcLine].ToString().Trim()
                    : "";
                var lineNum = Math.Max(1, srcLine + 1);
                return new SymbolUsage(
                    Symbol: symbol,
                    File: new FilePath(loc.Document.FilePath ?? file.Value),
                    Line: new LineNumber(lineNum),
                    Context: lineText);
            })
            .ToList();

        return usages.Skip(pagination.Offset).Take(pagination.Limit).ToList();
    }

    // ── ResolveTypeAsync ───────────────────────────────────────────────────────
    public async Task<ResolvedType?> ResolveTypeAsync(
        FilePath file, int line, SymbolName variable, CancellationToken ct = default)
    {
        var document = await GetDocumentAsync(file, ct);
        var semanticModel = await document.GetSemanticModelAsync(ct);
        var root = await document.GetSyntaxRootAsync(ct);
        if (semanticModel is null || root is null) return null;

        // Search both identifier usages and variable declarators (e.g. "var total = ...")
        var lineNodes = root.DescendantNodes()
            .Where(n => n.GetLocation().GetLineSpan().StartLinePosition.Line + 1 == line)
            .ToList();

        SyntaxNode? node = lineNodes.OfType<IdentifierNameSyntax>()
            .FirstOrDefault(n => n.Identifier.Text == variable.Value)
            ?? (SyntaxNode?)lineNodes.OfType<VariableDeclaratorSyntax>()
                .FirstOrDefault(n => n.Identifier.Text == variable.Value);

        if (node is null) return null;

        ITypeSymbol? typeSymbol;
        if (node is VariableDeclaratorSyntax vd)
        {
            typeSymbol = (semanticModel.GetDeclaredSymbol(vd, ct) as ILocalSymbol)?.Type;
        }
        else
        {
            var typeInfo = semanticModel.GetTypeInfo(node, ct);
            typeSymbol = typeInfo.Type ?? typeInfo.ConvertedType;
        }

        if (typeSymbol is null) return null;

        var typeLoc = typeSymbol.Locations.FirstOrDefault(l => l.IsInSource);
        return new ResolvedType(
            ShortName: typeSymbol.Name,
            FullName: typeSymbol.ToDisplayString(),
            Kind: MapSymbolKind(typeSymbol),
            IsNullable: typeSymbol.NullableAnnotation == NullableAnnotation.Annotated,
            File: typeLoc?.GetLineSpan().Path,
            Line: typeLoc != null ? typeLoc.GetLineSpan().StartLinePosition.Line + 1 : null,
            Assembly: typeSymbol.ContainingAssembly?.Name,
            IsExternal: typeSymbol.Locations.All(l => !l.IsInSource));
    }

    // ── GotoDefinitionAsync ────────────────────────────────────────────────────
    public async Task<SymbolDefinition?> GotoDefinitionAsync(
        FilePath file, int line, SymbolName symbol, CancellationToken ct = default)
    {
        var (_, roslynSymbol) = await ResolveSymbolAtAsync(file, line, symbol.Value, ct);
        if (roslynSymbol is null) return null;

        var loc = roslynSymbol.Locations.FirstOrDefault(l => l.IsInSource);
        bool isExternal = loc is null;

        if (!isExternal)
        {
            var span = loc!.GetLineSpan();
            var solution = await _workspace.GetSolutionAsync(ct);
            var srcDoc = solution.GetDocument(loc.SourceTree);
            string? context = null;
            if (srcDoc != null)
            {
                var text = await srcDoc.GetTextAsync(ct);
                var lineIdx = span.StartLinePosition.Line;
                context = lineIdx < text.Lines.Count ? text.Lines[lineIdx].ToString().Trim() : null;
            }
            return new SymbolDefinition(
                FullName: roslynSymbol.ToDisplayString(),
                Kind: MapSymbolKind(roslynSymbol),
                File: span.Path,
                Line: span.StartLinePosition.Line + 1,
                Context: context,
                IsExternal: false,
                Assembly: null,
                DecompiledSignature: null,
                XmlDoc: null);
        }

        return new SymbolDefinition(
            FullName: roslynSymbol.ToDisplayString(),
            Kind: MapSymbolKind(roslynSymbol),
            File: null,
            Line: null,
            Context: null,
            IsExternal: true,
            Assembly: roslynSymbol.ContainingAssembly?.Name,
            DecompiledSignature: roslynSymbol.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat),
            XmlDoc: roslynSymbol.GetDocumentationCommentXml());
    }

    // ── SearchAsync ────────────────────────────────────────────────────────────
    public async Task<IReadOnlyList<CodeSymbol>> SearchAsync(
        string pattern, DomainSymbolKind? kind, bool useRegex,
        Pagination pagination, bool includePackages = false, CancellationToken ct = default)
    {
        var solution = await _workspace.GetSolutionAsync(ct);

        System.Text.RegularExpressions.Regex regex;
        if (useRegex)
        {
            regex = new System.Text.RegularExpressions.Regex(pattern,
                System.Text.RegularExpressions.RegexOptions.Compiled);
        }
        else
        {
            var regexPattern = "^" + System.Text.RegularExpressions.Regex.Escape(pattern)
                .Replace("\\*", ".*").Replace("\\?", ".") + "$";
            regex = new System.Text.RegularExpressions.Regex(regexPattern,
                System.Text.RegularExpressions.RegexOptions.IgnoreCase |
                System.Text.RegularExpressions.RegexOptions.Compiled);
        }

        var allDecls = await SymbolFinder.FindSourceDeclarationsAsync(
            solution, s => regex.IsMatch(s), ct);

        var results = allDecls
            .Where(s => !kind.HasValue || MatchesKind(s, kind.Value))
            .SelectMany(s => s.Locations.Where(l => l.IsInSource).Select(l => (Symbol: s, Location: l)))
            .Select(x =>
            {
                var span = x.Location.GetLineSpan();
                var startLine = Math.Max(1, span.StartLinePosition.Line + 1);
                var endLine   = Math.Max(startLine, span.EndLinePosition.Line + 1);
                var containing = x.Symbol.ContainingType?.ToDisplayString()
                              ?? x.Symbol.ContainingNamespace?.ToDisplayString()
                              ?? "";
                if (string.IsNullOrWhiteSpace(containing)) containing = "global";
                return new CodeSymbol(
                    Name: new SymbolName(x.Symbol.Name),
                    ContainingType: new TypeFullName(containing),
                    Kind: MapSymbolKind(x.Symbol),
                    Scope: MapScope(x.Symbol.DeclaredAccessibility),
                    File: new FilePath(span.Path),
                    Location: new LineRange(
                        new LineNumber(startLine),
                        new LineNumber(endLine)))
                {
                    Signature = x.Symbol.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat)
                };
            })
            .ToList();

        if (includePackages)
        {
            var packageResults = SearchNuGetPackages(solution, regex, kind);
            var sourceNames = results.Select(r => r.Name.Value).ToHashSet(StringComparer.Ordinal);
            results.AddRange(packageResults.Where(r => !sourceNames.Contains(r.Name.Value)));
        }

        return results.Skip(pagination.Offset).Take(pagination.Limit).ToList();
    }

    // ── NuGet package search ───────────────────────────────────────────────────
    private static List<CodeSymbol> SearchNuGetPackages(
        Solution solution, System.Text.RegularExpressions.Regex regex, DomainSymbolKind? kind)
    {
        var results = new List<CodeSymbol>();
        var seenDlls = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var seenTypes = new HashSet<string>(StringComparer.Ordinal);

        foreach (var dllPath in GetNuGetPackageDlls(solution))
        {
            if (!seenDlls.Add(dllPath)) continue;
            foreach (var symbol in SearchAssemblyMetadata(dllPath, regex, kind))
            {
                var key = $"{symbol.ContainingType.Value}.{symbol.Name.Value}";
                if (seenTypes.Add(key))
                    results.Add(symbol);
            }
        }

        return results;
    }

    private static IEnumerable<string> GetNuGetPackageDlls(Solution solution)
    {
        foreach (var project in solution.Projects)
        {
            if (project.FilePath is null) continue;
            var assetsPath = Path.Combine(
                Path.GetDirectoryName(project.FilePath)!, "obj", "project.assets.json");
            if (!File.Exists(assetsPath)) continue;

            foreach (var dll in ParseNuGetAssetsDlls(assetsPath))
                yield return dll;
        }
    }

    private static IEnumerable<string> ParseNuGetAssetsDlls(string assetsPath)
    {
        using var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(assetsPath));
        var root = doc.RootElement;

        if (!root.TryGetProperty("packageFolders", out var foldersEl)) yield break;
        var packageFolders = foldersEl.EnumerateObject().Select(f => f.Name).ToList();

        if (!root.TryGetProperty("libraries", out var libs)) yield break;

        foreach (var lib in libs.EnumerateObject())
        {
            if (!lib.Value.TryGetProperty("type", out var typeEl) ||
                typeEl.GetString() != "package") continue;
            if (!lib.Value.TryGetProperty("path", out var pathEl)) continue;
            if (!lib.Value.TryGetProperty("files", out var filesEl)) continue;

            var libPath = pathEl.GetString()!;

            foreach (var fileEl in filesEl.EnumerateArray())
            {
                var fileName = fileEl.GetString()!;
                if (!fileName.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)) continue;
                // Skip ref assemblies — they have no method bodies and may lack type info
                if (fileName.Contains("/ref/", StringComparison.OrdinalIgnoreCase)) continue;

                foreach (var folder in packageFolders)
                {
                    var fullPath = Path.Combine(folder, libPath, fileName)
                        .Replace('/', Path.DirectorySeparatorChar);
                    if (File.Exists(fullPath))
                    {
                        yield return fullPath;
                        break;
                    }
                }
            }
        }
    }

    private static IEnumerable<CodeSymbol> SearchAssemblyMetadata(
        string dllPath, System.Text.RegularExpressions.Regex regex, DomainSymbolKind? kind)
    {
        ICSharpCode.Decompiler.CSharp.CSharpDecompiler decompiler;
        try
        {
            var settings = new DecompilerSettings { ThrowOnAssemblyResolveErrors = false };
            decompiler = new ICSharpCode.Decompiler.CSharp.CSharpDecompiler(dllPath, settings);
        }
        catch { yield break; }

        var assemblyName = Path.GetFileNameWithoutExtension(dllPath);

        foreach (var type in ICSharpCode.Decompiler.TypeSystem.TypeSystemExtensions
            .GetAllTypeDefinitions(decompiler.TypeSystem))
        {
            if (type.Accessibility != ILSpyAccessibility.Public) continue;
            if (type.Name.StartsWith('<')) continue;
            if (!regex.IsMatch(type.Name)) continue;

            var domainKind = MapILSpyKind(type.Kind);
            if (kind.HasValue && !MatchesKindDirect(domainKind, kind.Value)) continue;

            yield return new CodeSymbol(
                Name: new SymbolName(type.Name),
                ContainingType: new TypeFullName(
                    string.IsNullOrEmpty(type.Namespace) ? "global" : type.Namespace),
                Kind: domainKind,
                Scope: SymbolScope.Public,
                File: new FilePath(assemblyName),
                Location: new LineRange(new LineNumber(1), new LineNumber(1)));
        }
    }

    private static DomainSymbolKind MapILSpyKind(ILSpyTypeKind typeKind) => typeKind switch
    {
        ILSpyTypeKind.Interface => DomainSymbolKind.Interface,
        ILSpyTypeKind.Enum      => DomainSymbolKind.Enum,
        ILSpyTypeKind.Struct    => DomainSymbolKind.Struct,
        ILSpyTypeKind.Delegate  => DomainSymbolKind.Delegate,
        _                       => DomainSymbolKind.Class,
    };

    private static bool MatchesKindDirect(DomainSymbolKind symbolKind, DomainSymbolKind filterKind) =>
        filterKind == DomainSymbolKind.Type
            ? TypeKinds.Contains(symbolKind)
            : symbolKind == filterKind;

    // ── HoverAsync ─────────────────────────────────────────────────────────────
    public async Task<SymbolHover?> HoverAsync(
        FilePath file, int line, SymbolName symbol, CancellationToken ct = default)
    {
        var (_, roslynSymbol) = await ResolveSymbolAtAsync(file, line, symbol.Value, ct);
        if (roslynSymbol is null) return null;

        var loc = roslynSymbol.Locations.FirstOrDefault(l => l.IsInSource);
        var xmlDoc = roslynSymbol.GetDocumentationCommentXml();

        IReadOnlyList<ParameterInfo> parameters = roslynSymbol is IMethodSymbol ms
            ? ms.Parameters.Select(p => new ParameterInfo(p.Name, p.Type.ToDisplayString(), p.HasExplicitDefaultValue)).ToList()
            : [];

        string returnType = roslynSymbol switch
        {
            IMethodSymbol m   => m.ReturnType.ToDisplayString(),
            IPropertySymbol p => p.Type.ToDisplayString(),
            IFieldSymbol f    => f.Type.ToDisplayString(),
            _                 => ""
        };

        bool isAsync   = roslynSymbol is IMethodSymbol asyncMs && asyncMs.IsAsync;
        bool isVirtual = roslynSymbol is IMethodSymbol vms && (vms.IsVirtual || vms.IsOverride || vms.IsAbstract);

        return new SymbolHover(
            Name: roslynSymbol.Name,
            FullName: roslynSymbol.ToDisplayString(),
            Kind: MapSymbolKind(roslynSymbol),
            Signature: roslynSymbol.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat),
            Accessibility: roslynSymbol.DeclaredAccessibility.ToString(),
            IsAsync: isAsync,
            IsVirtual: isVirtual,
            ReturnType: returnType,
            Parameters: parameters,
            XmlDoc: ParseXmlDoc(xmlDoc),
            File: loc?.GetLineSpan().Path,
            Line: loc != null ? loc.GetLineSpan().StartLinePosition.Line + 1 : null,
            IsExternal: loc is null,
            Assembly: loc is null ? roslynSymbol.ContainingAssembly?.Name : null);
    }

    // ── FindCallersAsync ───────────────────────────────────────────────────────
    public async Task<IReadOnlyList<CodeSymbol>> FindCallersAsync(
        FilePath file, int line, SymbolName symbol,
        Pagination pagination, CancellationToken ct = default)
    {
        var (_, roslynSymbol) = await ResolveSymbolAtAsync(file, line, symbol.Value, ct);
        if (roslynSymbol is null) return [];

        var solution = await _workspace.GetSolutionAsync(ct);
        var refs = await SymbolFinder.FindReferencesAsync(roslynSymbol, solution, ct);

        var callers = new HashSet<ISymbol>(SymbolEqualityComparer.Default);
        var results = new List<CodeSymbol>();

        foreach (var refLocation in refs.SelectMany(r => r.Locations))
        {
            ct.ThrowIfCancellationRequested();
            var semanticModel = await refLocation.Document.GetSemanticModelAsync(ct);
            if (semanticModel is null) continue;

            var root = await refLocation.Document.GetSyntaxRootAsync(ct);
            var node = root?.FindNode(refLocation.Location.SourceSpan);
            if (node is null) continue;

            // Walk up to find the containing method/property
            var containingNode = node.Ancestors()
                .FirstOrDefault(n => n is MethodDeclarationSyntax
                                   or PropertyDeclarationSyntax
                                   or ConstructorDeclarationSyntax
                                   or AccessorDeclarationSyntax);

            if (containingNode is null) continue;
            var callerSymbol = semanticModel.GetDeclaredSymbol(containingNode, ct);
            if (callerSymbol is null || !callers.Add(callerSymbol)) continue;

            var loc = callerSymbol.Locations.FirstOrDefault(l => l.IsInSource);
            if (loc is null) continue;
            var span = loc.GetLineSpan();

            results.Add(new CodeSymbol(
                Name: new SymbolName(callerSymbol.Name),
                ContainingType: new TypeFullName(
                    callerSymbol.ContainingType?.ToDisplayString() ?? "global"),
                Kind: MapSymbolKind(callerSymbol),
                Scope: MapScope(callerSymbol.DeclaredAccessibility),
                File: new FilePath(span.Path),
                Location: new LineRange(
                    new LineNumber(Math.Max(1, span.StartLinePosition.Line + 1)),
                    new LineNumber(Math.Max(1, span.EndLinePosition.Line + 1)))));
        }

        return results.Skip(pagination.Offset).Take(pagination.Limit).ToList();
    }

    // ── FindCalleesAsync ───────────────────────────────────────────────────────
    public async Task<IReadOnlyList<CodeSymbol>> FindCalleesAsync(
        FilePath file, int line, SymbolName symbol,
        Pagination pagination, CancellationToken ct = default)
    {
        var document = await GetDocumentAsync(file, ct);
        var semanticModel = await document.GetSemanticModelAsync(ct);
        var root = await document.GetSyntaxRootAsync(ct);
        if (semanticModel is null || root is null) return [];

        // Find the method node at the given line
        var methodNode = root.DescendantNodes()
            .OfType<MethodDeclarationSyntax>()
            .FirstOrDefault(m =>
                m.Identifier.Text == symbol.Value &&
                m.GetLocation().GetLineSpan().StartLinePosition.Line + 1 == line)
            ?? root.DescendantNodes()
                .OfType<MethodDeclarationSyntax>()
                .FirstOrDefault(m => m.Identifier.Text == symbol.Value);

        if (methodNode is null) return [];

        var seen = new HashSet<ISymbol>(SymbolEqualityComparer.Default);
        var results = new List<CodeSymbol>();

        foreach (var invocation in methodNode.DescendantNodes().OfType<InvocationExpressionSyntax>())
        {
            ct.ThrowIfCancellationRequested();
            var callee = semanticModel.GetSymbolInfo(invocation, ct).Symbol;
            if (callee is null || !seen.Add(callee)) continue;

            var loc = callee.Locations.FirstOrDefault(l => l.IsInSource);
            string filePath;
            LineRange location;

            if (loc != null)
            {
                var span = loc.GetLineSpan();
                filePath = span.Path;
                location = new LineRange(
                    new LineNumber(Math.Max(1, span.StartLinePosition.Line + 1)),
                    new LineNumber(Math.Max(1, span.EndLinePosition.Line + 1)));
            }
            else
            {
                filePath = file.Value;
                location = new LineRange(new LineNumber(1), new LineNumber(1));
            }

            results.Add(new CodeSymbol(
                Name: new SymbolName(callee.Name),
                ContainingType: new TypeFullName(
                    callee.ContainingType?.ToDisplayString() ?? "global"),
                Kind: MapSymbolKind(callee),
                Scope: MapScope(callee.DeclaredAccessibility),
                File: new FilePath(filePath),
                Location: location));
        }

        return results.Skip(pagination.Offset).Take(pagination.Limit).ToList();
    }

    // ── FindOverridesAsync ─────────────────────────────────────────────────────
    public async Task<IReadOnlyList<CodeSymbol>> FindOverridesAsync(
        FilePath file, int line, SymbolName symbol,
        Pagination pagination, CancellationToken ct = default)
    {
        var (_, roslynSymbol) = await ResolveSymbolAtAsync(file, line, symbol.Value, ct);
        if (roslynSymbol is null) return [];

        var solution = await _workspace.GetSolutionAsync(ct);
        var overrides = await SymbolFinder.FindOverridesAsync(roslynSymbol, solution, null, ct);

        var results = overrides
            .SelectMany(s => s.Locations.Where(l => l.IsInSource).Select(l => (Symbol: s, Loc: l)))
            .Select(x =>
            {
                var span = x.Loc.GetLineSpan();
                return new CodeSymbol(
                    Name: new SymbolName(x.Symbol.Name),
                    ContainingType: new TypeFullName(
                        x.Symbol.ContainingType?.ToDisplayString() ?? "global"),
                    Kind: MapSymbolKind(x.Symbol),
                    Scope: MapScope(x.Symbol.DeclaredAccessibility),
                    File: new FilePath(span.Path),
                    Location: new LineRange(
                        new LineNumber(Math.Max(1, span.StartLinePosition.Line + 1)),
                        new LineNumber(Math.Max(1, span.EndLinePosition.Line + 1))));
            })
            .ToList();

        return results.Skip(pagination.Offset).Take(pagination.Limit).ToList();
    }

    // ── FindImplementorsAsync ──────────────────────────────────────────────────
    public async Task<IReadOnlyList<CodeSymbol>> FindImplementorsAsync(
        TypeFullName interfaceName, Pagination pagination, CancellationToken ct = default)
    {
        var solution = await _workspace.GetSolutionAsync(ct);

        var ifaceDecls = await SymbolFinder.FindSourceDeclarationsAsync(
            solution, s => s == interfaceName.Value || s == interfaceName.Value.Split('.').Last(), ct);

        var iface = ifaceDecls.OfType<INamedTypeSymbol>()
            .FirstOrDefault(s => s.TypeKind == TypeKind.Interface &&
                                 s.ToDisplayString() == interfaceName.Value)
                 ?? ifaceDecls.OfType<INamedTypeSymbol>()
                    .FirstOrDefault(s => s.TypeKind == TypeKind.Interface);

        if (iface is null) return [];

        var impls = await SymbolFinder.FindImplementationsAsync(iface, solution, null, ct);

        var results = impls
            .OfType<INamedTypeSymbol>()
            .SelectMany(s => s.Locations.Where(l => l.IsInSource).Select(l => (Symbol: s, Loc: l)))
            .Select(x =>
            {
                var span = x.Loc.GetLineSpan();
                return new CodeSymbol(
                    Name: new SymbolName(x.Symbol.Name),
                    ContainingType: new TypeFullName(
                        x.Symbol.ContainingNamespace?.ToDisplayString() ?? "global"),
                    Kind: DomainSymbolKind.Class,
                    Scope: MapScope(x.Symbol.DeclaredAccessibility),
                    File: new FilePath(span.Path),
                    Location: new LineRange(
                        new LineNumber(Math.Max(1, span.StartLinePosition.Line + 1)),
                        new LineNumber(Math.Max(1, span.EndLinePosition.Line + 1))));
            })
            .ToList();

        return results.Skip(pagination.Offset).Take(pagination.Limit).ToList();
    }

    // ── GetInheritanceAsync ────────────────────────────────────────────────────
    public async Task<InheritanceChain> GetInheritanceAsync(
        TypeFullName typeName, CancellationToken ct = default)
    {
        var solution = await _workspace.GetSolutionAsync(ct);
        var decls = await SymbolFinder.FindSourceDeclarationsAsync(
            solution, s => s == typeName.Value || s == typeName.Value.Split('.').Last(), ct);

        var typeSymbol = decls.OfType<INamedTypeSymbol>()
            .FirstOrDefault(s => s.ToDisplayString() == typeName.Value)
                     ?? decls.OfType<INamedTypeSymbol>().FirstOrDefault();

        if (typeSymbol is null)
            return new InheritanceChain(typeName.Value, [], [], []);

        // Base chain
        var baseChain = new List<TypeReference>();
        var current = typeSymbol.BaseType;
        while (current != null && current.SpecialType != SpecialType.System_Object)
        {
            baseChain.Add(ToTypeReference(current));
            current = current.BaseType;
        }

        // Interfaces
        var interfaces = typeSymbol.AllInterfaces
            .Select(i => ToTypeReference(i))
            .ToList();

        // Derived types in project
        var derived = await SymbolFinder.FindDerivedClassesAsync(typeSymbol, solution, null, ct);
        var derivedRefs = derived
            .SelectMany(d => d.Locations.Where(l => l.IsInSource).Take(1)
                .Select(l => ToTypeReference(d, l)))
            .ToList();

        return new InheritanceChain(typeName.Value, baseChain, interfaces, derivedRefs);
    }

    private static TypeReference ToTypeReference(INamedTypeSymbol s, Location? srcLoc = null)
    {
        var loc = srcLoc ?? s.Locations.FirstOrDefault(l => l.IsInSource);
        bool isExternal = loc is null || !loc.IsInSource;
        var span = loc?.GetLineSpan();
        return new TypeReference(
            Name: s.Name,
            FullName: s.ToDisplayString(),
            File: isExternal ? null : span?.Path,
            Line: isExternal ? null : (span?.StartLinePosition.Line + 1),
            IsExternal: isExternal,
            Assembly: isExternal ? s.ContainingAssembly?.Name : null);
    }

    // ── GetDependencyAsync ─────────────────────────────────────────────────────
    public async Task<DependencyInfo> GetDependencyAsync(
        TypeFullName typeName, CancellationToken ct = default)
    {
        var solution = await _workspace.GetSolutionAsync(ct);
        var decls = await SymbolFinder.FindSourceDeclarationsAsync(
            solution, s => s == typeName.Value || s == typeName.Value.Split('.').Last(), ct);

        var typeSymbol = decls.OfType<INamedTypeSymbol>()
            .FirstOrDefault(s => s.ToDisplayString() == typeName.Value)
                     ?? decls.OfType<INamedTypeSymbol>().FirstOrDefault();

        if (typeSymbol is null)
            return new DependencyInfo(typeName.Value, "", [], [], 0, 0, 0);

        var fileLoc = typeSymbol.Locations.FirstOrDefault(l => l.IsInSource);

        // uses: collect unique types from fields, properties, method parameters
        var usesMap = new Dictionary<string, DependencyRef>(StringComparer.Ordinal);
        foreach (var member in typeSymbol.GetMembers())
        {
            ITypeSymbol? depType = member switch
            {
                IFieldSymbol f    => f.Type,
                IPropertySymbol p => p.Type,
                _ => null
            };
            if (depType != null)
                AddDep(usesMap, depType, "field");

            if (member is IMethodSymbol ms)
                foreach (var param in ms.Parameters)
                    AddDep(usesMap, param.Type, "parameter");
        }

        // usedBy: find all references to this type
        var refs = await SymbolFinder.FindReferencesAsync(typeSymbol, solution, ct);
        var usedByMap = new Dictionary<string, DependencyRef>(StringComparer.Ordinal);
        foreach (var refLoc in refs.SelectMany(r => r.Locations))
        {
            var sem = await refLoc.Document.GetSemanticModelAsync(ct);
            if (sem is null) continue;
            var root = await refLoc.Document.GetSyntaxRootAsync(ct);
            var node = root?.FindNode(refLoc.Location.SourceSpan);
            var containing = node?.Ancestors()
                .Select(n => sem.GetDeclaredSymbol(n, ct))
                .FirstOrDefault(s => s is INamedTypeSymbol);
            if (containing is INamedTypeSymbol containingType &&
                containingType.ToDisplayString() != typeName.Value)
            {
                var key = containingType.ToDisplayString();
                if (!usedByMap.ContainsKey(key))
                {
                    var loc = containingType.Locations.FirstOrDefault(l => l.IsInSource);
                    bool ext = loc is null;
                    usedByMap[key] = new DependencyRef(
                        containingType.Name, key, DomainSymbolKind.Class,
                        ext ? null : loc?.GetLineSpan().Path,
                        ext, "usage");
                }
            }
        }

        int efferent = usesMap.Count;
        int afferent = usedByMap.Count;
        double instability = efferent + afferent == 0 ? 0
            : (double)efferent / (efferent + afferent);

        return new DependencyInfo(
            TypeName: typeName.Value,
            File: fileLoc?.GetLineSpan().Path ?? "",
            Uses: [.. usesMap.Values],
            UsedBy: [.. usedByMap.Values],
            AfferentCoupling: afferent,
            EfferentCoupling: efferent,
            Instability: Math.Round(instability, 2));
    }

    private static void AddDep(Dictionary<string, DependencyRef> map, ITypeSymbol type, string relation)
    {
        var key = type.ToDisplayString();
        if (map.ContainsKey(key)) return;
        bool isExternal = type.Locations.All(l => !l.IsInSource);
        var loc = type.Locations.FirstOrDefault(l => l.IsInSource);
        map[key] = new DependencyRef(
            Name: type.Name,
            FullName: key,
            Kind: DomainSymbolKind.Class,
            File: loc?.GetLineSpan().Path,
            IsExternal: isExternal,
            Relation: relation);
    }

    // ── FindDeadCodeAsync ──────────────────────────────────────────────────────
    public async Task<IReadOnlyList<CodeSymbol>> FindDeadCodeAsync(
        bool includePublic, Pagination pagination, CancellationToken ct = default)
    {
        var solution = await _workspace.GetSolutionAsync(ct);
        var dead = new List<CodeSymbol>();

        foreach (var project in solution.Projects)
        {
            var compilation = await project.GetCompilationAsync(ct);
            if (compilation is null) continue;

            foreach (var tree in compilation.SyntaxTrees)
            {
                ct.ThrowIfCancellationRequested();
                var root = await tree.GetRootAsync(ct);
                var model = compilation.GetSemanticModel(tree);

                var members = root.DescendantNodes()
                    .Where(n => n is MethodDeclarationSyntax
                              or PropertyDeclarationSyntax
                              or FieldDeclarationSyntax
                              or ClassDeclarationSyntax
                              or InterfaceDeclarationSyntax);

                foreach (var memberNode in members)
                {
                    var sym = model.GetDeclaredSymbol(memberNode, ct);
                    if (sym is null) continue;

                    bool isPublic = sym.DeclaredAccessibility == Accessibility.Public;
                    if (isPublic && !includePublic) continue;

                    var refs = await SymbolFinder.FindReferencesAsync(sym, solution, ct);
                    bool hasRefs = refs.Any(r => r.Locations.Any());
                    if (hasRefs) continue;

                    var loc = sym.Locations.FirstOrDefault(l => l.IsInSource);
                    if (loc is null) continue;
                    var span = loc.GetLineSpan();

                    dead.Add(new CodeSymbol(
                        Name: new SymbolName(sym.Name),
                        ContainingType: new TypeFullName(
                            sym.ContainingType?.ToDisplayString() ?? "global"),
                        Kind: MapSymbolKind(sym),
                        Scope: MapScope(sym.DeclaredAccessibility),
                        File: new FilePath(span.Path),
                        Location: new LineRange(
                            new LineNumber(Math.Max(1, span.StartLinePosition.Line + 1)),
                            new LineNumber(Math.Max(1, span.EndLinePosition.Line + 1)))));
                }
            }
        }

        return dead.Skip(pagination.Offset).Take(pagination.Limit).ToList();
    }

    // ── EditSymbolAsync ────────────────────────────────────────────────────────
    public async Task<EditResult> EditSymbolAsync(
        FilePath file, SymbolName name, int? line, string content,
        bool dryRun, bool keepTrivia = true, CancellationToken ct = default)
    {
        var document = await GetDocumentAsync(file, ct);
        var root = await document.GetSyntaxRootAsync(ct);
        if (root is null)
            return EditResult.Failure("Failed to parse syntax tree");

        // 1. Find the target node
        var candidates = FindMemberNodes(root, name.Value);
        if (!candidates.Any())
            return EditResult.Failure($"Symbol '{name}' not found in {file}");

        SyntaxNode? targetNode;
        if (line.HasValue)
            targetNode = candidates.FirstOrDefault(n =>
                n.GetLocation().GetLineSpan().StartLinePosition.Line + 1 == line.Value);
        else if (candidates.Count == 1)
            targetNode = candidates[0];
        else
            return EditResult.Ambiguous(candidates
                .Select(n =>
                {
                    var span = n.GetLocation().GetLineSpan();
                    var sig = n switch
                    {
                        MethodDeclarationSyntax m => m.Identifier.Text,
                        _ => n.ToString().Split('\n')[0].Trim()
                    };
                    return (sig, span.StartLinePosition.Line + 1, span.EndLinePosition.Line + 1);
                }).ToList());

        if (targetNode is null)
            return EditResult.Failure($"Symbol '{name}' not found at line {line}");

        // 2. Parse the new content — wrap in a dummy class so Roslyn can parse a method
        var wrappedContent = $"class __DotScoutWrapper__ {{\n{content}\n}}";
        var newTree = CSharpSyntaxTree.ParseText(wrappedContent,
            new CSharpParseOptions(RoslynLanguageVersion.Latest), cancellationToken: ct);

        var syntaxErrors = newTree.GetDiagnostics()
            .Where(d => d.Severity == Microsoft.CodeAnalysis.DiagnosticSeverity.Error)
            .ToList();

        if (syntaxErrors.Any())
            return new EditResult(
                File: file.Value,
                Symbol: name.Value,
                EditApplied: false,
                ReplacedFrom: null, ReplacedTo: null,
                NewFrom: null, NewTo: null,
                Diff: null,
                CompileErrors: syntaxErrors.Select(d =>
                {
                    var loc = d.Location.GetLineSpan();
                    return new CompileDiagnostic(d.Id, d.GetMessage(),
                        null,
                        loc.IsValid ? loc.StartLinePosition.Line : null,
                        loc.IsValid ? loc.StartLinePosition.Character + 1 : null,
                        DomainSeverity.Error);
                }).ToList(),
                CompileWarnings: []);

        // 3. Extract the new member from the wrapper class
        var newRoot = await newTree.GetRootAsync(ct);
        var wrapperClass = newRoot.DescendantNodes().OfType<ClassDeclarationSyntax>().First();
        var newMember = wrapperClass.Members.FirstOrDefault();
        if (newMember is null)
            return EditResult.Failure("Could not extract member from provided content");

        // 4. Preserve leading trivia (attributes, XML doc, indentation) from original if keepTrivia
        if (keepTrivia)
        {
            var originalLeadingTrivia = targetNode.GetLeadingTrivia();
            newMember = newMember.WithLeadingTrivia(originalLeadingTrivia);
        }

        // 5. Replace in the syntax tree
        var oldSpan = targetNode.GetLocation().GetLineSpan();
        var newRoot2 = root.ReplaceNode(targetNode, newMember);

        // 6. Format
        var newDocument = document.WithSyntaxRoot(newRoot2);
        var formatted = await Formatter.FormatAsync(newDocument, cancellationToken: ct);
        var formattedRoot = await formatted.GetSyntaxRootAsync(ct);
        var formattedText = (await formatted.GetTextAsync(ct)).ToString();

        // Find new line range of the replaced member
        var newMemberInFormatted = formattedRoot?.DescendantNodes()
            .FirstOrDefault(n => n is MemberDeclarationSyntax &&
                ((MemberDeclarationSyntax)n).ToString().Contains(name.Value));
        var newSpan = newMemberInFormatted?.GetLocation().GetLineSpan();

        // 7. Compute diff (simple line-based unified diff)
        var originalText = (await document.GetTextAsync(ct)).ToString();
        var diff = ComputeSimpleDiff(originalText, formattedText,
            oldSpan.StartLinePosition.Line, oldSpan.EndLinePosition.Line);

        if (dryRun)
        {
            return new EditResult(
                File: file.Value,
                Symbol: name.Value,
                EditApplied: false,
                ReplacedFrom: oldSpan.StartLinePosition.Line + 1,
                ReplacedTo: oldSpan.EndLinePosition.Line + 1,
                NewFrom: newSpan?.StartLinePosition.Line + 1,
                NewTo: newSpan?.EndLinePosition.Line + 1,
                Diff: diff,
                CompileErrors: [],
                CompileWarnings: []);
        }

        // 8. Write atomically
        var tmpPath = file.Value + ".dotscout.tmp";
        await System.IO.File.WriteAllTextAsync(tmpPath, formattedText, ct);
        System.IO.File.Move(tmpPath, file.Value, overwrite: true);

        // 9. Return result
        return new EditResult(
            File: file.Value,
            Symbol: name.Value,
            EditApplied: true,
            ReplacedFrom: oldSpan.StartLinePosition.Line + 1,
            ReplacedTo: oldSpan.EndLinePosition.Line + 1,
            NewFrom: newSpan?.StartLinePosition.Line + 1,
            NewTo: newSpan?.EndLinePosition.Line + 1,
            Diff: diff,
            CompileErrors: [],
            CompileWarnings: []);
    }

    private static string ComputeSimpleDiff(string original, string updated, int startLine, int endLine)
    {
        var origLines = original.Split('\n');
        var newLines = updated.Split('\n');
        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"@@ -{startLine + 1},{endLine - startLine + 1} +{startLine + 1},? @@");
        for (int i = startLine; i <= Math.Min(endLine, origLines.Length - 1); i++)
            sb.AppendLine($"-{origLines[i]}");
        for (int i = startLine; i < Math.Min(startLine + (endLine - startLine + 2), newLines.Length); i++)
            sb.AppendLine($"+{newLines[i]}");
        return sb.ToString();
    }

    // ── ExtractMethodAsync ────────────────────────────────────────────────────
    public async Task<ExtractMethodResult> ExtractMethodAsync(
        FilePath file, int fromLine, int toLine, string methodName,
        bool dryRun, CancellationToken ct = default)
    {
        var document = await GetDocumentAsync(file, ct);
        var root = await document.GetSyntaxRootAsync(ct);
        var semanticModel = await document.GetSemanticModelAsync(ct);

        if (root is null || semanticModel is null)
            throw new InvalidOperationException("Could not load document syntax");

        // 1. Find all statements fully contained in [fromLine, toLine]
        var allStatements = root.DescendantNodes()
            .OfType<StatementSyntax>()
            .Where(s =>
            {
                if (s.Parent is not BlockSyntax) return false;
                var span = s.GetLocation().GetLineSpan();
                var start = span.StartLinePosition.Line + 1;
                var end   = span.EndLinePosition.Line + 1;
                return start >= fromLine && end <= toLine;
            })
            .ToList();

        if (!allStatements.Any())
            throw new InvalidOperationException(
                $"No extractable statements found in lines {fromLine}–{toLine}. " +
                "Make sure the lines are inside a method body.");

        // Keep only top-level statements (not nested inside selected ones)
        var selectedStatements = allStatements
            .Where(s => !allStatements.Any(other => other != s && other.Contains(s)))
            .OrderBy(s => s.SpanStart)
            .ToList();

        // 2. Find containing method
        var containingMethod = selectedStatements[0].Ancestors()
            .OfType<MethodDeclarationSyntax>()
            .FirstOrDefault()
            ?? throw new InvalidOperationException(
                "Selected lines are not inside a method body.");

        // 3. Data flow analysis
        DataFlowAnalysis? dataFlow;
        try
        {
            dataFlow = selectedStatements.Count == 1
                ? semanticModel.AnalyzeDataFlow(selectedStatements[0])
                : semanticModel.AnalyzeDataFlow(selectedStatements.First(), selectedStatements.Last());
        }
        catch
        {
            dataFlow = null;
        }

        var inVars  = dataFlow?.DataFlowsIn
            .Where(v => v is ILocalSymbol or IParameterSymbol)
            .ToList() ?? [];
        var outVars = dataFlow is not null
            ? dataFlow.WrittenInside.Where(v => dataFlow.ReadOutside.Contains(v)).ToList()
            : [];

        // 4. Return type
        string returnType = "void";
        string? returnVarName = null;
        if (outVars.Count == 1)
        {
            var sym = outVars[0];
            returnType    = (sym as ILocalSymbol)?.Type.ToDisplayString()
                         ?? (sym as IParameterSymbol)?.Type.ToDisplayString()
                         ?? "var";
            returnVarName = sym.Name;
        }

        // 5. Parameters
        var paramList = inVars.Select(v =>
        {
            var typeName = v is ILocalSymbol ls
                ? ls.Type.ToDisplayString()
                : ((IParameterSymbol)v).Type.ToDisplayString();
            return $"{typeName} {v.Name}";
        }).ToList();
        var paramStr = string.Join(", ", paramList);
        var argStr   = string.Join(", ", inVars.Select(v => v.Name));

        // 6. Access modifier
        bool isStatic = containingMethod.Modifiers.Any(m => m.IsKind(SyntaxKind.StaticKeyword));
        string accessMod = isStatic ? "private static" : "private";

        // 7. Build extracted method body text
        var bodyText = string.Concat(selectedStatements.Select(s =>
            s.ToFullString().TrimEnd('\r', '\n', ' ') + "\n"));

        string methodSource = returnVarName != null
            ? $"{accessMod} {returnType} {methodName}({paramStr})\n{{\n    {bodyText.TrimEnd()}\n    return {returnVarName};\n}}"
            : $"{accessMod} {returnType} {methodName}({paramStr})\n{{\n    {bodyText.TrimEnd()}\n}}";

        // 8. Call site
        string callText = returnVarName != null
            ? $"var {returnVarName} = {methodName}({argStr});"
            : $"{methodName}({argStr});";

        var beforeText = string.Join("\n", selectedStatements.Select(s => s.ToString().Trim()));
        var callSite   = new CallSiteReplacement(fromLine, beforeText, callText);

        // 9. Build new root: replace selected statements with call
        var callNode = SyntaxFactory.ParseStatement(callText + "\n")
            .WithLeadingTrivia(selectedStatements[0].GetLeadingTrivia());

        SyntaxNode newRoot;
        if (selectedStatements.Count == 1)
        {
            newRoot = root.ReplaceNode(selectedStatements[0], callNode);
        }
        else
        {
            // Replace first statement with call, remove the rest
            var nodesToRemove = selectedStatements.Skip(1).ToList();
            newRoot = root.ReplaceNode(selectedStatements[0], callNode);
            // Find and remove the rest (they shifted after replace)
            foreach (var stmt in nodesToRemove)
            {
                var match = newRoot.DescendantNodes()
                    .OfType<StatementSyntax>()
                    .FirstOrDefault(s => s.ToString() == stmt.ToString()
                        && s.GetLocation().GetLineSpan().StartLinePosition.Line + 1 >= fromLine
                        && s.GetLocation().GetLineSpan().StartLinePosition.Line + 1 <= toLine + 5);
                if (match != null)
                    newRoot = newRoot.RemoveNode(match, SyntaxRemoveOptions.KeepNoTrivia) ?? newRoot;
            }
        }

        // 10. Insert new method after containing method
        var updatedContaining = newRoot.DescendantNodes()
            .OfType<MethodDeclarationSyntax>()
            .FirstOrDefault(m => m.Identifier.Text == containingMethod.Identifier.Text
                              && m.ParameterList.Parameters.Count == containingMethod.ParameterList.Parameters.Count)
            ?? newRoot.DescendantNodes()
                .OfType<MethodDeclarationSyntax>()
                .FirstOrDefault(m => m.Identifier.Text == containingMethod.Identifier.Text)
            ?? throw new InvalidOperationException("Could not find containing method in updated tree");

        var newMethodNode = SyntaxFactory.ParseMemberDeclaration(methodSource + "\n")
            ?? throw new InvalidOperationException("Could not parse extracted method");

        newRoot = newRoot.InsertNodesAfter(updatedContaining, [newMethodNode]);

        // 11. Format
        var newDoc  = document.WithSyntaxRoot(newRoot);
        newDoc      = await Formatter.FormatAsync(newDoc, cancellationToken: ct);
        var newText = (await newDoc.GetTextAsync(ct)).ToString();

        // 12. Compute where the new method ended up
        var newDocRoot = await newDoc.GetSyntaxRootAsync(ct);
        var insertedLine = newDocRoot?.DescendantNodes()
            .OfType<MethodDeclarationSyntax>()
            .FirstOrDefault(m => m.Identifier.Text == methodName)
            ?.GetLocation().GetLineSpan().StartLinePosition.Line + 1 ?? 0;

        var extractedMethod = new ExtractedMethod(
            methodName,
            $"{accessMod} {returnType} {methodName}({paramStr})",
            insertedLine,
            methodSource);

        var origText = (await document.GetTextAsync(ct)).ToString();
        var diff     = ComputeSimpleDiff(origText, newText, fromLine - 1, toLine - 1);

        if (dryRun)
            return new ExtractMethodResult(file.Value, true, false, extractedMethod, callSite, diff, []);

        // 13. Atomic write
        var tmp = file.Value + ".dotscout.tmp";
        await System.IO.File.WriteAllTextAsync(tmp, newText, ct);
        System.IO.File.Move(tmp, file.Value, overwrite: true);

        return new ExtractMethodResult(file.Value, false, true, extractedMethod, callSite, diff, []);
    }

    // ── FindImplementationsAsync ──────────────────────────────────────────────
    public async Task<IReadOnlyList<SymbolDefinition>> FindImplementationsAsync(
        FilePath file, int line, SymbolName symbol, CancellationToken ct = default)
    {
        var (_, roslynSymbol) = await ResolveSymbolAtAsync(file, line, symbol.Value, ct);
        if (roslynSymbol is null) return [];

        var solution = await _workspace.GetSolutionAsync(ct);
        IEnumerable<ISymbol> impls;

        if (roslynSymbol is IMethodSymbol or IPropertySymbol or IEventSymbol)
            impls = await SymbolFinder.FindImplementationsAsync(roslynSymbol, solution, null, ct);
        else if (roslynSymbol is INamedTypeSymbol { TypeKind: TypeKind.Interface } iface)
            impls = await SymbolFinder.FindImplementationsAsync(iface, solution, null, ct);
        else
            impls = [];

        return impls
            .SelectMany(s => s.Locations.Where(l => l.IsInSource).Take(1).Select(l => (Symbol: s, Loc: l)))
            .Select(x =>
            {
                var span = x.Loc.GetLineSpan();
                var solution2 = _workspace.GetSolutionAsync(ct).GetAwaiter().GetResult();
                var doc = solution2.GetDocument(x.Loc.SourceTree);
                string? ctx = null;
                if (doc != null)
                {
                    var text = doc.GetTextAsync(ct).GetAwaiter().GetResult();
                    var li = span.StartLinePosition.Line;
                    ctx = li < text.Lines.Count ? text.Lines[li].ToString().Trim() : null;
                }
                return new SymbolDefinition(
                    FullName: x.Symbol.ToDisplayString(),
                    Kind: MapSymbolKind(x.Symbol),
                    File: span.Path,
                    Line: span.StartLinePosition.Line + 1,
                    Context: ctx,
                    IsExternal: false,
                    Assembly: null,
                    DecompiledSignature: x.Symbol.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat),
                    XmlDoc: null);
            })
            .ToList();
    }

    // ── CountReferencesAsync ───────────────────────────────────────────────────
    public async Task<int> CountReferencesAsync(
        FilePath file, int line, SymbolName symbol, CancellationToken ct = default)
    {
        var (_, roslynSymbol) = await ResolveSymbolAtAsync(file, line, symbol.Value, ct);
        if (roslynSymbol is null) return 0;

        var solution = await _workspace.GetSolutionAsync(ct);
        var refs = await SymbolFinder.FindReferencesAsync(roslynSymbol, solution, ct);
        return refs.Sum(r => r.Locations.Count());
    }

    // ── GetContextAsync ────────────────────────────────────────────────────────
    public async Task<SymbolContext?> GetContextAsync(
        FilePath file, int line, SymbolName symbol, CancellationToken ct = default)
    {
        var document = await GetDocumentAsync(file, ct);
        var semanticModel = await document.GetSemanticModelAsync(ct);
        var root = await document.GetSyntaxRootAsync(ct);
        if (semanticModel is null || root is null) return null;

        var (_, roslynSymbol) = await ResolveSymbolAtAsync(file, line, symbol.Value, ct);
        if (roslynSymbol is null) return null;

        var symbolLoc = roslynSymbol.Locations.FirstOrDefault(l => l.IsInSource);
        if (symbolLoc is null) return null;

        // Get source for the symbol
        var candidates = FindMemberNodes(root, symbol.Value);
        var targetNode = candidates.FirstOrDefault(n =>
            n.GetLocation().GetLineSpan().StartLinePosition.Line + 1 == line)
            ?? (candidates.Count == 1 ? candidates[0] : null);

        if (targetNode is null) return null;

        var span = targetNode.GetLocation().GetLineSpan();
        var startLine = Math.Max(1, span.StartLinePosition.Line + 1);
        var endLine = Math.Max(startLine, span.EndLinePosition.Line + 1);
        var sourceText = targetNode.ToFullString().Trim();
        var signature = roslynSymbol.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat);
        var kind = MapSymbolKind(roslynSymbol).ToString();

        // Collect unique type references from the symbol body
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var deps = new List<ContextDependency>();

        foreach (var node in targetNode.DescendantNodes().OfType<IdentifierNameSyntax>())
        {
            ct.ThrowIfCancellationRequested();
            var symInfo = semanticModel.GetSymbolInfo(node, ct).Symbol;
            if (symInfo is null) continue;

            INamedTypeSymbol? typeRef = symInfo switch
            {
                INamedTypeSymbol t => t,
                IMethodSymbol m => m.ContainingType,
                IPropertySymbol p => p.ContainingType,
                IFieldSymbol f => f.ContainingType,
                _ => null
            };

            if (typeRef is null) continue;
            var fullName = typeRef.ToDisplayString();
            if (!seen.Add(fullName)) continue;
            if (fullName == roslynSymbol.ContainingType?.ToDisplayString()) continue;
            if (fullName.StartsWith("System.", StringComparison.Ordinal) && typeRef.SpecialType != SpecialType.None) continue;

            var depLoc = typeRef.Locations.FirstOrDefault(l => l.IsInSource);
            bool isExternal = depLoc is null;
            var depSpan = depLoc?.GetLineSpan();

            deps.Add(new ContextDependency(
                Name: typeRef.Name,
                FullName: fullName,
                Kind: MapSymbolKind(typeRef).ToString(),
                Signature: typeRef.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat),
                File: isExternal ? null : depSpan?.Path,
                Line: isExternal ? null : depSpan?.StartLinePosition.Line + 1,
                IsExternal: isExternal));
        }

        return new SymbolContext(symbol.Value, kind, signature, sourceText, startLine, endLine, deps);
    }

    // ── MoveToFileAsync ────────────────────────────────────────────────────────
    public async Task<MoveToFileResult> MoveToFileAsync(
        FilePath file, SymbolName symbol, int? line,
        string newFilePath, bool dryRun, CancellationToken ct = default)
    {
        var document = await GetDocumentAsync(file, ct);
        var root = await document.GetSyntaxRootAsync(ct);
        if (root is null)
            return new MoveToFileResult(file.Value, newFilePath, false);

        // Find the type node to move
        var candidates = root.DescendantNodes()
            .OfType<BaseTypeDeclarationSyntax>()
            .Where(n => GetTypeName(n) == symbol.Value)
            .ToList();

        BaseTypeDeclarationSyntax? typeNode;
        if (line.HasValue)
            typeNode = candidates.FirstOrDefault(n =>
                n.GetLocation().GetLineSpan().StartLinePosition.Line + 1 == line.Value);
        else
            typeNode = candidates.Count == 1 ? candidates[0] : null;

        if (typeNode is null)
            return new MoveToFileResult(file.Value, newFilePath, false);

        // Collect usings and namespace from the original file
        var usings = root.DescendantNodes()
            .OfType<UsingDirectiveSyntax>()
            .Select(u => u.ToString().Trim())
            .ToList();

        var ns = root.DescendantNodes()
            .OfType<BaseNamespaceDeclarationSyntax>()
            .FirstOrDefault()?.Name.ToString() ?? "";

        var typeSource = typeNode.ToFullString().Trim();

        // Build new file content
        var sb = new System.Text.StringBuilder();
        foreach (var u in usings)
            sb.AppendLine(u);
        if (usings.Any()) sb.AppendLine();
        if (!string.IsNullOrEmpty(ns))
        {
            sb.AppendLine($"namespace {ns};");
            sb.AppendLine();
        }
        sb.AppendLine(typeSource);
        var newFileContent = sb.ToString();

        // Remove type from original
        var newRoot = root.RemoveNode(typeNode, SyntaxRemoveOptions.KeepNoTrivia) ?? root;
        var newDoc = document.WithSyntaxRoot(newRoot);
        var formatted = await Formatter.FormatAsync(newDoc, cancellationToken: ct);
        var updatedOriginal = (await formatted.GetTextAsync(ct)).ToString();

        var origText = (await document.GetTextAsync(ct)).ToString();
        var diff = ComputeSimpleDiff(origText, updatedOriginal, 0, origText.Split('\n').Length);

        if (dryRun)
            return new MoveToFileResult(file.Value, newFilePath, false, diff);

        // Write new file
        var dir = Path.GetDirectoryName(newFilePath);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        await System.IO.File.WriteAllTextAsync(newFilePath, newFileContent, ct);

        // Write updated original
        var tmpPath = file.Value + ".dotscout.tmp";
        await System.IO.File.WriteAllTextAsync(tmpPath, updatedOriginal, ct);
        System.IO.File.Move(tmpPath, file.Value, overwrite: true);

        return new MoveToFileResult(file.Value, newFilePath, true, diff);
    }

    // ── ConvertBodyAsync ───────────────────────────────────────────────────────
    public async Task<EditResult> ConvertBodyAsync(
        FilePath file, int line, SymbolName symbol, CancellationToken ct = default)
    {
        var document = await GetDocumentAsync(file, ct);
        var root = await document.GetSyntaxRootAsync(ct);
        if (root is null)
            return EditResult.Failure("Could not parse syntax tree");

        // Find method or property at the given line
        var target = root.DescendantNodes()
            .Where(n => n is MethodDeclarationSyntax or PropertyDeclarationSyntax)
            .FirstOrDefault(n =>
            {
                var s = n.GetLocation().GetLineSpan();
                return s.StartLinePosition.Line + 1 == line;
            });

        if (target is null)
            return EditResult.Failure($"No method or property found at line {line}");

        SyntaxNode? converted = null;

        if (target is MethodDeclarationSyntax method)
        {
            if (method.ExpressionBody != null)
            {
                // expression → block
                var returnStmt = SyntaxFactory.ReturnStatement(method.ExpressionBody.Expression)
                    .WithLeadingTrivia(SyntaxFactory.Whitespace("    "));
                var block = SyntaxFactory.Block(returnStmt);
                converted = method
                    .WithExpressionBody(null)
                    .WithSemicolonToken(SyntaxFactory.Token(SyntaxKind.None))
                    .WithBody(block);
            }
            else if (method.Body != null)
            {
                // block → expression (only if single return statement)
                var stmts = method.Body.Statements;
                if (stmts.Count == 1 && stmts[0] is ReturnStatementSyntax ret && ret.Expression != null)
                {
                    var arrow = SyntaxFactory.ArrowExpressionClause(ret.Expression);
                    converted = method
                        .WithBody(null)
                        .WithExpressionBody(arrow)
                        .WithSemicolonToken(SyntaxFactory.Token(SyntaxKind.SemicolonToken));
                }
            }
        }
        else if (target is PropertyDeclarationSyntax prop)
        {
            if (prop.ExpressionBody != null)
            {
                // expression → block getter
                var getter = SyntaxFactory.AccessorDeclaration(SyntaxKind.GetAccessorDeclaration)
                    .WithBody(SyntaxFactory.Block(
                        SyntaxFactory.ReturnStatement(prop.ExpressionBody.Expression)));
                converted = prop
                    .WithExpressionBody(null)
                    .WithSemicolonToken(SyntaxFactory.Token(SyntaxKind.None))
                    .WithAccessorList(SyntaxFactory.AccessorList(
                        SyntaxFactory.SingletonList(getter)));
            }
            else if (prop.AccessorList?.Accessors.Count == 1 &&
                     prop.AccessorList.Accessors[0].Body?.Statements.Count == 1 &&
                     prop.AccessorList.Accessors[0].Body!.Statements[0] is ReturnStatementSyntax retProp &&
                     retProp.Expression != null)
            {
                converted = prop
                    .WithAccessorList(null)
                    .WithExpressionBody(SyntaxFactory.ArrowExpressionClause(retProp.Expression))
                    .WithSemicolonToken(SyntaxFactory.Token(SyntaxKind.SemicolonToken));
            }
        }

        if (converted is null)
            return EditResult.Failure("Cannot convert: body is not a simple expression or single-return block");

        var oldSpan = target.GetLocation().GetLineSpan();
        var newRoot = root.ReplaceNode(target, converted);
        var newDoc = document.WithSyntaxRoot(newRoot);
        var formatted = await Formatter.FormatAsync(newDoc, cancellationToken: ct);
        var formattedText = (await formatted.GetTextAsync(ct)).ToString();
        var origText = (await document.GetTextAsync(ct)).ToString();
        var diff = ComputeSimpleDiff(origText, formattedText,
            oldSpan.StartLinePosition.Line, oldSpan.EndLinePosition.Line);

        var tmp = file.Value + ".dotscout.tmp";
        await System.IO.File.WriteAllTextAsync(tmp, formattedText, ct);
        System.IO.File.Move(tmp, file.Value, overwrite: true);

        return new EditResult(
            File: file.Value,
            Symbol: symbol.Value,
            EditApplied: true,
            ReplacedFrom: oldSpan.StartLinePosition.Line + 1,
            ReplacedTo: oldSpan.EndLinePosition.Line + 1,
            NewFrom: null, NewTo: null,
            Diff: diff,
            CompileErrors: [], CompileWarnings: []);
    }

    // ── EncapsulateFieldAsync ─────────────────────────────────────────────────
    public async Task<EditResult> EncapsulateFieldAsync(
        FilePath file, int line, SymbolName symbol, CancellationToken ct = default)
    {
        var document = await GetDocumentAsync(file, ct);
        var semanticModel = await document.GetSemanticModelAsync(ct);
        var root = await document.GetSyntaxRootAsync(ct);
        if (root is null || semanticModel is null)
            return EditResult.Failure("Could not parse syntax tree");

        // Find field at the given line
        var fieldDecl = root.DescendantNodes()
            .OfType<FieldDeclarationSyntax>()
            .FirstOrDefault(f =>
            {
                var s = f.GetLocation().GetLineSpan();
                return s.StartLinePosition.Line + 1 == line &&
                       f.Declaration.Variables.Any(v => v.Identifier.Text == symbol.Value);
            });

        if (fieldDecl is null)
            return EditResult.Failure($"No field '{symbol.Value}' found at line {line}");

        var variable = fieldDecl.Declaration.Variables
            .First(v => v.Identifier.Text == symbol.Value);
        var fieldSym = semanticModel.GetDeclaredSymbol(variable, ct) as IFieldSymbol;
        if (fieldSym is null)
            return EditResult.Failure("Could not resolve field symbol");

        var fieldType = fieldDecl.Declaration.Type;
        var propName = char.ToUpperInvariant(symbol.Value[0]) + symbol.Value[1..];
        var backingName = "_" + char.ToLowerInvariant(symbol.Value[0]) + symbol.Value[1..];

        // If the field is already private and named with underscore, just create property
        // Otherwise rename field to backing name
        bool alreadyBacking = symbol.Value.StartsWith('_');
        string finalBacking = alreadyBacking ? symbol.Value : backingName;
        if (alreadyBacking)
            propName = char.ToUpperInvariant(symbol.Value[1]) + symbol.Value[2..];

        // Build property declaration
        var getter = SyntaxFactory.AccessorDeclaration(SyntaxKind.GetAccessorDeclaration)
            .WithSemicolonToken(SyntaxFactory.Token(SyntaxKind.SemicolonToken));
        var setter = SyntaxFactory.AccessorDeclaration(SyntaxKind.SetAccessorDeclaration)
            .WithSemicolonToken(SyntaxFactory.Token(SyntaxKind.SemicolonToken));

        // Determine property accessibility (mirrors field)
        var accessMods = fieldSym.DeclaredAccessibility == Accessibility.Public
            ? SyntaxFactory.TokenList(SyntaxFactory.Token(SyntaxKind.PublicKeyword))
            : SyntaxFactory.TokenList(SyntaxFactory.Token(SyntaxKind.PublicKeyword));

        var propDecl = SyntaxFactory.PropertyDeclaration(fieldType, propName)
            .WithModifiers(accessMods)
            .WithAccessorList(SyntaxFactory.AccessorList(
                SyntaxFactory.List(new[] { getter, setter })))
            .WithLeadingTrivia(fieldDecl.GetLeadingTrivia());

        // Rename field to backing name and make it private if public
        FieldDeclarationSyntax updatedField;
        if (!alreadyBacking)
        {
            var newVar = variable.WithIdentifier(SyntaxFactory.Identifier(finalBacking));
            var newDecl = fieldDecl.Declaration.WithVariables(
                SyntaxFactory.SingletonSeparatedList(newVar));
            var privateMods = SyntaxFactory.TokenList(SyntaxFactory.Token(SyntaxKind.PrivateKeyword));
            updatedField = fieldDecl
                .WithDeclaration(newDecl)
                .WithModifiers(privateMods)
                .WithLeadingTrivia(fieldDecl.GetLeadingTrivia());
        }
        else
        {
            updatedField = fieldDecl;
        }

        var oldSpan = fieldDecl.GetLocation().GetLineSpan();

        // Replace field with field + property
        var newRoot = root.ReplaceNode(fieldDecl, new SyntaxNode[] { updatedField, propDecl });
        var newDoc = document.WithSyntaxRoot(newRoot);
        var formatted = await Formatter.FormatAsync(newDoc, cancellationToken: ct);
        var formattedText = (await formatted.GetTextAsync(ct)).ToString();
        var origText = (await document.GetTextAsync(ct)).ToString();
        var diff = ComputeSimpleDiff(origText, formattedText,
            oldSpan.StartLinePosition.Line, oldSpan.EndLinePosition.Line);

        var tmp = file.Value + ".dotscout.tmp";
        await System.IO.File.WriteAllTextAsync(tmp, formattedText, ct);
        System.IO.File.Move(tmp, file.Value, overwrite: true);

        return new EditResult(
            File: file.Value,
            Symbol: symbol.Value,
            EditApplied: true,
            ReplacedFrom: oldSpan.StartLinePosition.Line + 1,
            ReplacedTo: oldSpan.EndLinePosition.Line + 1,
            NewFrom: null, NewTo: null,
            Diff: diff,
            CompileErrors: [], CompileWarnings: []);
    }

    // ── Helpers ────────────────────────────────────────────────────────────────

    // Returns null when the file is not part of the workspace (caller decides what to do).
    private async Task<Document?> TryGetDocumentAsync(FilePath file, CancellationToken ct)
    {
        var solution = await _workspace.GetSolutionAsync(ct);
        var documents = solution.Projects.SelectMany(p => p.Documents).ToList();

        // 1. Exact match (absolute path passed directly)
        var doc = documents.FirstOrDefault(d =>
            string.Equals(d.FilePath, file.Value, StringComparison.OrdinalIgnoreCase));
        if (doc != null) return doc;

        // 2. Resolve relative path against cwd and try again
        var absolute = Path.GetFullPath(file.Value);
        doc = documents.FirstOrDefault(d =>
            string.Equals(d.FilePath, absolute, StringComparison.OrdinalIgnoreCase));
        if (doc != null) return doc;

        // 3. Filename-only fallback — only when the path does NOT point to a real file on
        //    disk. If the file exists on disk but isn't in the workspace we must not
        //    silently substitute a different file that happens to share the same name.
        if (!File.Exists(absolute))
        {
            var fileName = Path.GetFileName(file.Value);
            doc = documents.FirstOrDefault(d =>
                string.Equals(Path.GetFileName(d.FilePath), fileName, StringComparison.OrdinalIgnoreCase));
            if (doc != null) return doc;
        }

        return null;
    }

    private async Task<Document> GetDocumentAsync(FilePath file, CancellationToken ct)
    {
        var doc = await TryGetDocumentAsync(file, ct);
        if (doc != null) return doc;

        var absolute = Path.GetFullPath(file.Value);
        var solution = await _workspace.GetSolutionAsync(ct);
        var documents = solution.Projects.SelectMany(p => p.Documents).ToList();
        throw new FileNotFoundException(
            $"Document not found in workspace: {absolute}\n" +
            $"Available documents: {string.Join(", ", documents.Take(5).Select(d => d.FilePath))}");
    }

    private async Task<(Document? Document, ISymbol? Symbol)> ResolveSymbolAtAsync(
        FilePath file, int line, string symbolName, CancellationToken ct)
    {
        var document = await GetDocumentAsync(file, ct);
        var semanticModel = await document.GetSemanticModelAsync(ct);
        var root = await document.GetSyntaxRootAsync(ct);
        if (semanticModel is null || root is null) return (document, null);

        // Find identifier matching name on the given line
        var nodes = root.DescendantNodes()
            .OfType<IdentifierNameSyntax>()
            .Where(n =>
                n.Identifier.Text == symbolName &&
                n.GetLocation().GetLineSpan().StartLinePosition.Line + 1 == line)
            .ToList();

        foreach (var node in nodes)
        {
            var sym = semanticModel.GetSymbolInfo(node, ct).Symbol
                   ?? semanticModel.GetDeclaredSymbol(node.Parent!, ct);
            if (sym != null) return (document, sym);
        }

        // Fallback: look at declaration nodes on that line
        var declNode = root.DescendantNodes()
            .FirstOrDefault(n =>
                n is MemberDeclarationSyntax or BaseTypeDeclarationSyntax &&
                n.GetLocation().GetLineSpan().StartLinePosition.Line + 1 == line);

        if (declNode != null)
        {
            var sym = semanticModel.GetDeclaredSymbol(declNode, ct);
            if (sym != null) return (document, sym);
        }

        return (document, null);
    }

    private static List<SyntaxNode> FindMemberNodes(SyntaxNode root, string name)
    {
        return root.DescendantNodes()
            .Where(n => n switch
            {
                MethodDeclarationSyntax m      => m.Identifier.Text == name,
                PropertyDeclarationSyntax p    => p.Identifier.Text == name,
                FieldDeclarationSyntax f       => f.Declaration.Variables.Any(v => v.Identifier.Text == name),
                ConstructorDeclarationSyntax c => c.Identifier.Text == name,
                BaseTypeDeclarationSyntax t    => t switch
                {
                    TypeDeclarationSyntax td  => td.Identifier.Text == name,
                    EnumDeclarationSyntax ed  => ed.Identifier.Text == name,
                    _                         => false
                },
                _ => false
            })
            .ToList();
    }

    private static IReadOnlyList<CodeSymbol> GetMemberSymbols(INamedTypeSymbol type, string file)
    {
        return type.GetMembers()
            .Where(m => m.Locations.Any(l => l.IsInSource)
                && !m.IsImplicitlyDeclared
                && !(m is IMethodSymbol { AssociatedSymbol: not null }))
            .Select(m =>
            {
                var loc = m.Locations.First(l => l.IsInSource).GetLineSpan();
                var startLine = Math.Max(1, loc.StartLinePosition.Line + 1);
                var endLine   = Math.Max(startLine, loc.EndLinePosition.Line + 1);
                var containing = type.ToDisplayString();
                return new CodeSymbol(
                    Name: new SymbolName(string.IsNullOrWhiteSpace(m.Name) ? m.Kind.ToString() : m.Name),
                    ContainingType: new TypeFullName(containing),
                    Kind: MapSymbolKind(m),
                    Scope: MapScope(m.DeclaredAccessibility),
                    File: new FilePath(file),
                    Location: new LineRange(
                        new LineNumber(startLine),
                        new LineNumber(endLine)))
                {
                    Signature = m.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat)
                };
            })
            .ToList();
    }

    private static string GetNamespaceFromSyntax(SyntaxNode node)
    {
        var parent = node.Parent;
        while (parent != null)
        {
            if (parent is FileScopedNamespaceDeclarationSyntax fns) return fns.Name.ToString();
            if (parent is NamespaceDeclarationSyntax ns)             return ns.Name.ToString();
            parent = parent.Parent;
        }
        return "";
    }

    private static SymbolScope GetScopeFromSyntax(BaseTypeDeclarationSyntax node)
    {
        var m = node.Modifiers;
        if (m.Any(SyntaxKind.PublicKeyword))    return SymbolScope.Public;
        if (m.Any(SyntaxKind.PrivateKeyword))
            return m.Any(SyntaxKind.ProtectedKeyword) ? SymbolScope.PrivateProtected : SymbolScope.Private;
        if (m.Any(SyntaxKind.ProtectedKeyword))
            return m.Any(SyntaxKind.InternalKeyword) ? SymbolScope.ProtectedInternal : SymbolScope.Protected;
        if (m.Any(SyntaxKind.InternalKeyword))  return SymbolScope.Internal;
        return SymbolScope.Internal;
    }

    private static string GetTypeName(BaseTypeDeclarationSyntax node) => node switch
    {
        TypeDeclarationSyntax t => t.Identifier.Text,
        EnumDeclarationSyntax e => e.Identifier.Text,
        _                       => node.ToString()
    };

    private static DomainSymbolKind MapTypeKind(BaseTypeDeclarationSyntax node) => node switch
    {
        ClassDeclarationSyntax     => DomainSymbolKind.Class,
        InterfaceDeclarationSyntax => DomainSymbolKind.Interface,
        EnumDeclarationSyntax      => DomainSymbolKind.Enum,
        StructDeclarationSyntax    => DomainSymbolKind.Struct,
        RecordDeclarationSyntax r  => r.ClassOrStructKeyword.IsKind(SyntaxKind.StructKeyword)
                                         ? DomainSymbolKind.Struct
                                         : DomainSymbolKind.Class,
        _                          => DomainSymbolKind.Class
    };

    private static DomainSymbolKind MapSymbolKind(ISymbol symbol) => symbol switch
    {
        INamedTypeSymbol t => t.TypeKind switch
        {
            TypeKind.Class     => DomainSymbolKind.Class,
            TypeKind.Interface => DomainSymbolKind.Interface,
            TypeKind.Enum      => DomainSymbolKind.Enum,
            TypeKind.Struct    => DomainSymbolKind.Struct,
            TypeKind.Delegate  => DomainSymbolKind.Delegate,
            _                  => DomainSymbolKind.Class
        },
        IMethodSymbol    => DomainSymbolKind.Method,
        IPropertySymbol  => DomainSymbolKind.Property,
        IFieldSymbol     => DomainSymbolKind.Field,
        IEventSymbol     => DomainSymbolKind.Event,
        INamespaceSymbol => DomainSymbolKind.Namespace,
        ILocalSymbol     => DomainSymbolKind.LocalVariable,
        IParameterSymbol => DomainSymbolKind.Parameter,
        _                => DomainSymbolKind.Unknown
    };

    private static readonly HashSet<DomainSymbolKind> TypeKinds =
    [
        DomainSymbolKind.Class,
        DomainSymbolKind.Struct,
        DomainSymbolKind.Interface,
        DomainSymbolKind.Enum,
        DomainSymbolKind.Delegate,
    ];

    private static bool MatchesKind(ISymbol symbol, DomainSymbolKind kind) =>
        kind == DomainSymbolKind.Type
            ? TypeKinds.Contains(MapSymbolKind(symbol))
            : MapSymbolKind(symbol) == kind;

    private static DomainSymbolKind MapSymbolKind(ITypeSymbol symbol) => symbol switch
    {
        INamedTypeSymbol t => t.TypeKind switch
        {
            TypeKind.Class     => DomainSymbolKind.Class,
            TypeKind.Interface => DomainSymbolKind.Interface,
            TypeKind.Enum      => DomainSymbolKind.Enum,
            TypeKind.Struct    => DomainSymbolKind.Struct,
            TypeKind.Delegate  => DomainSymbolKind.Delegate,
            _                  => DomainSymbolKind.Class
        },
        _ => DomainSymbolKind.Class
    };

    private static SymbolScope MapScope(Accessibility? accessibility) => accessibility switch
    {
        Accessibility.Public              => SymbolScope.Public,
        Accessibility.Internal            => SymbolScope.Internal,
        Accessibility.Protected           => SymbolScope.Protected,
        Accessibility.ProtectedOrInternal => SymbolScope.ProtectedInternal,
        Accessibility.Private             => SymbolScope.Private,
        Accessibility.ProtectedAndInternal => SymbolScope.PrivateProtected,
        _                                 => SymbolScope.Unknown
    };

    private static XmlDocumentation? ParseXmlDoc(string? xml)
    {
        if (string.IsNullOrWhiteSpace(xml)) return null;
        try
        {
            var doc = System.Xml.Linq.XDocument.Parse(xml);
            var summary = doc.Descendants("summary").FirstOrDefault()?.Value.Trim();
            var returns = doc.Descendants("returns").FirstOrDefault()?.Value.Trim();
            var parms = doc.Descendants("param")
                .Select(p => new ParamDoc(
                    p.Attribute("name")?.Value ?? "",
                    p.Value.Trim()))
                .ToList();
            return new XmlDocumentation(summary, parms, returns);
        }
        catch { return null; }
    }
}
