using DotScout.Domain.Entities;
using DotScout.Domain.Ports;
using DotScout.Domain.ValueObjects;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

using DomainSymbolKind = DotScout.Domain.Enums.SymbolKind;

namespace DotScout.Infrastructure.Roslyn;

internal sealed class RoslynMetricsCalculator : IMetricsCalculator
{
    private readonly RoslynWorkspaceProvider _workspace;

    public RoslynMetricsCalculator(RoslynWorkspaceProvider workspace)
        => _workspace = workspace;

    public async Task<IReadOnlyList<TypeMetrics>> CalculateFileAsync(
        FilePath file, Pagination pagination, CancellationToken ct = default)
    {
        var document = await GetDocumentAsync(file, ct);
        var root = await document.GetSyntaxRootAsync(ct);
        if (root is null) return [];

        var results = root.DescendantNodes()
            .OfType<MethodDeclarationSyntax>()
            .Select(m => CalculateMethod(m, file.Value))
            .ToList();

        return results.Skip(pagination.Offset).Take(pagination.Limit).ToList();
    }

    public async Task<TypeMetrics?> CalculateSymbolAsync(
        FilePath file, SymbolName symbol, CancellationToken ct = default)
    {
        var document = await GetDocumentAsync(file, ct);
        var root = await document.GetSyntaxRootAsync(ct);
        if (root is null) return null;

        var method = root.DescendantNodes()
            .OfType<MethodDeclarationSyntax>()
            .FirstOrDefault(m => m.Identifier.Text == symbol.Value);

        return method is null ? null : CalculateMethod(method, file.Value);
    }

    private static TypeMetrics CalculateMethod(MethodDeclarationSyntax method, string file)
    {
        var span = method.GetLocation().GetLineSpan();
        int startLine = span.StartLinePosition.Line + 1;
        int endLine = span.EndLinePosition.Line + 1;
        int linesOfCode = endLine - startLine + 1;

        int branches = CountBranches(method);
        int cyclomatic = branches + 1;

        // Maintainability Index formula (SEI):
        // MI = max(0, (171 - 5.2 * ln(HalsteadVolume) - 0.23 * CC - 16.2 * ln(LOC)) * 100 / 171)
        // Simplified version without full Halstead: use LOC as proxy
        double halstead = Math.Max(1, linesOfCode * 4.0); // rough estimate
        double mi = Math.Max(0, (171 - 5.2 * Math.Log(halstead) - 0.23 * cyclomatic - 16.2 * Math.Log(Math.Max(1, linesOfCode))) * 100 / 171);
        int maintainability = (int)Math.Round(mi);

        string rating = cyclomatic switch
        {
            <= 5 => "Good",
            <= 10 => "Moderate",
            _ => "Poor"
        };

        return new TypeMetrics(
            Name: method.Identifier.Text,
            Kind: DomainSymbolKind.Method,
            File: file,
            Line: startLine,
            LinesOfCode: linesOfCode,
            CyclomaticComplexity: cyclomatic,
            MaintainabilityIndex: maintainability,
            Rating: rating);
    }

    private static int CountBranches(SyntaxNode node)
    {
        int count = 0;
        foreach (var child in node.DescendantNodes())
        {
            count += child switch
            {
                IfStatementSyntax => 1,
                ElseClauseSyntax => 1,
                SwitchSectionSyntax => 1,
                WhileStatementSyntax => 1,
                ForStatementSyntax => 1,
                ForEachStatementSyntax => 1,
                CatchClauseSyntax => 1,
                ConditionalExpressionSyntax => 1,    // ternary ?:
                BinaryExpressionSyntax b when
                    b.IsKind(SyntaxKind.LogicalAndExpression) ||
                    b.IsKind(SyntaxKind.LogicalOrExpression) => 1,
                BinaryExpressionSyntax b when
                    b.IsKind(SyntaxKind.CoalesceExpression) => 1,  // ??
                _ => 0
            };
        }
        return count;
    }

    private async Task<Document> GetDocumentAsync(FilePath file, CancellationToken ct)
    {
        var solution = await _workspace.GetSolutionAsync(ct);
        return solution.Projects
            .SelectMany(p => p.Documents)
            .FirstOrDefault(d => string.Equals(
                d.FilePath, file.Value, StringComparison.OrdinalIgnoreCase))
            ?? throw new FileNotFoundException($"Document not found: {file.Value}");
    }
}
