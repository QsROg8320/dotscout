using DotScout.Domain.Entities;
using DotScout.Domain.Ports;
using DotScout.Domain.ValueObjects;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using DomainSeverity = DotScout.Domain.Enums.DiagnosticSeverity;
using RoslynSeverity = Microsoft.CodeAnalysis.DiagnosticSeverity;

namespace DotScout.Infrastructure.Roslyn;

internal sealed class RoslynCompileChecker : ICompileChecker
{
    private readonly RoslynWorkspaceProvider _workspace;

    public RoslynCompileChecker(RoslynWorkspaceProvider workspace)
        => _workspace = workspace;

    public async Task<IReadOnlyList<CompileDiagnostic>> CheckProjectAsync(
        DomainSeverity minSeverity = DomainSeverity.Warning,
        CancellationToken ct = default)
    {
        var solution = await _workspace.GetSolutionAsync(ct);
        var results = new List<CompileDiagnostic>();

        foreach (var project in solution.Projects)
        {
            ct.ThrowIfCancellationRequested();
            var compilation = await project.GetCompilationAsync(ct);
            if (compilation is null) continue;

            var diags = compilation.GetDiagnostics(ct)
                .Where(d => !d.IsSuppressed && MapSeverity(d.Severity) >= minSeverity);

            foreach (var d in diags)
                results.Add(MapDiagnostic(d));
        }

        return results;
    }

    public async Task<IReadOnlyList<CompileDiagnostic>> CheckFileAsync(
        FilePath file, string content, CancellationToken ct = default)
    {
        var solution = await _workspace.GetSolutionAsync(ct);

        // Find the document to get its project's metadata references
        var document = solution.Projects
            .SelectMany(p => p.Documents)
            .FirstOrDefault(d => string.Equals(
                d.FilePath, file.Value, StringComparison.OrdinalIgnoreCase));

        var references = document?.Project.MetadataReferences
            ?? solution.Projects.FirstOrDefault()?.MetadataReferences
            ?? [];

        var syntaxTree = CSharpSyntaxTree.ParseText(content,
            new CSharpParseOptions(LanguageVersion.Latest), cancellationToken: ct);

        var compilation = CSharpCompilation.Create(
            "__DotScoutCheck__",
            [syntaxTree],
            references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        return compilation.GetDiagnostics(ct)
            .Where(d => !d.IsSuppressed && d.Severity >= RoslynSeverity.Warning)
            .Select(MapDiagnostic)
            .ToList();
    }

    private static CompileDiagnostic MapDiagnostic(Microsoft.CodeAnalysis.Diagnostic d)
    {
        var loc = d.Location.GetLineSpan();
        return new CompileDiagnostic(
            Code: d.Id,
            Message: d.GetMessage(),
            File: loc.IsValid ? loc.Path : null,
            Line: loc.IsValid ? loc.StartLinePosition.Line + 1 : null,
            Column: loc.IsValid ? loc.StartLinePosition.Character + 1 : null,
            Severity: MapSeverity(d.Severity));
    }

    private static DomainSeverity MapSeverity(RoslynSeverity s) => s switch
    {
        RoslynSeverity.Error   => DomainSeverity.Error,
        RoslynSeverity.Warning => DomainSeverity.Warning,
        RoslynSeverity.Info    => DomainSeverity.Info,
        _                      => DomainSeverity.Hidden
    };
}
