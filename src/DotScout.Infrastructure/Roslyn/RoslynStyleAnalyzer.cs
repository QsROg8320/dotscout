using System.Collections.Immutable;
using DotScout.Domain.Entities;
using DotScout.Domain.Ports;
using DotScout.Domain.ValueObjects;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Formatting;
using DomainSeverity = DotScout.Domain.Enums.DiagnosticSeverity;
using RoslynDiagnostic = Microsoft.CodeAnalysis.Diagnostic;
using RoslynSeverity = Microsoft.CodeAnalysis.DiagnosticSeverity;

namespace DotScout.Infrastructure.Roslyn;

internal sealed class RoslynStyleAnalyzer : IStyleAnalyzer
{
    private readonly RoslynWorkspaceProvider _workspace;

    public bool LastCheckFoundEditorConfig { get; private set; } = true;
    public bool LastCheckFoundAnalyzers { get; private set; } = true;

    public RoslynStyleAnalyzer(RoslynWorkspaceProvider workspace)
        => _workspace = workspace;

    public async Task<IReadOnlyList<StyleViolation>> CheckAsync(
        FilePath? file, DomainSeverity minSeverity,
        Pagination pagination, CancellationToken ct = default)
    {
        var solution = await _workspace.GetSolutionAsync(ct);
        var allViolations = new List<StyleViolation>();

        // Check editorconfig presence by looking up from the file path (or project root)
        var searchDir = file != null
            ? Path.GetDirectoryName(file.Value)
            : solution.Projects.FirstOrDefault()?.FilePath is { } pf
                ? Path.GetDirectoryName(pf)
                : null;
        LastCheckFoundEditorConfig = FindEditorConfig(searchDir) != null;

        bool foundAnyAnalyzers = false;

        foreach (var project in solution.Projects)
        {
            ct.ThrowIfCancellationRequested();
            var compilation = await project.GetCompilationAsync(ct);
            if (compilation is null) continue;

            // Get IDE style analyzers from loaded analyzers in the project
            var analyzers = project.AnalyzerReferences
                .SelectMany(r => r.GetAnalyzers(LanguageNames.CSharp))
                .Where(a =>
                {
                    var id = a.GetType().FullName ?? "";
                    return id.Contains("Style", StringComparison.OrdinalIgnoreCase) ||
                           id.Contains("Naming", StringComparison.OrdinalIgnoreCase) ||
                           id.Contains("IDE", StringComparison.OrdinalIgnoreCase);
                })
                .ToImmutableArray();

            if (!analyzers.IsEmpty) foundAnyAnalyzers = true;

            if (analyzers.IsEmpty)
            {
                // Fallback: run basic formatting check via Roslyn Formatter
                foreach (var doc in project.Documents)
                {
                    if (file != null && !string.Equals(doc.FilePath, file.Value, StringComparison.OrdinalIgnoreCase))
                        continue;
                    ct.ThrowIfCancellationRequested();
                    var formatted = await Formatter.FormatAsync(doc, cancellationToken: ct);
                    var origText = await doc.GetTextAsync(ct);
                    var newText = await formatted.GetTextAsync(ct);
                    if (origText.ToString() != newText.ToString())
                        allViolations.Add(new StyleViolation(
                            RuleId: "IDE0055",
                            Category: "Formatting",
                            Message: "Fix formatting",
                            File: doc.FilePath ?? "",
                            Line: 1, Column: 1,
                            Severity: DomainSeverity.Warning,
                            SuggestedFix: null));
                }
                continue;
            }

            var compilationWithAnalyzers = compilation.WithAnalyzers(analyzers,
                new AnalyzerOptions(ImmutableArray<AdditionalText>.Empty));

            var diagnostics = await compilationWithAnalyzers.GetAnalyzerDiagnosticsAsync(ct);

            foreach (var d in diagnostics.Where(d => !d.IsSuppressed && MapSeverity(d.Severity) >= minSeverity))
            {
                if (file != null)
                {
                    var loc = d.Location.GetLineSpan();
                    if (!string.Equals(loc.Path, file.Value, StringComparison.OrdinalIgnoreCase))
                        continue;
                }

                allViolations.Add(MapViolation(d));
            }
        }

        LastCheckFoundAnalyzers = foundAnyAnalyzers;
        return allViolations.Skip(pagination.Offset).Take(pagination.Limit).ToList();
    }

    private static string? FindEditorConfig(string? startDir)
    {
        var dir = startDir != null ? new DirectoryInfo(startDir) : null;
        while (dir != null)
        {
            var candidate = Path.Combine(dir.FullName, ".editorconfig");
            if (File.Exists(candidate)) return candidate;
            dir = dir.Parent;
        }
        return null;
    }

    public async Task<StyleFixResult> FixAsync(
        FilePath file, bool dryRun, CancellationToken ct = default)
    {
        var solution = await _workspace.GetSolutionAsync(ct);
        var document = solution.Projects
            .SelectMany(p => p.Documents)
            .FirstOrDefault(d => string.Equals(d.FilePath, file.Value, StringComparison.OrdinalIgnoreCase));

        if (document is null)
            return new StyleFixResult(file.Value, dryRun, [], null, []);

        var formatted = await Formatter.FormatAsync(document, cancellationToken: ct);
        var origText = (await document.GetTextAsync(ct)).ToString();
        var newText = (await formatted.GetTextAsync(ct)).ToString();

        if (origText == newText)
            return new StyleFixResult(file.Value, dryRun, [], null, []);

        // Compute a simple diff
        var diff = ComputeDiff(origText, newText);

        if (!dryRun)
        {
            var tmp = file.Value + ".dotscout.tmp";
            await File.WriteAllTextAsync(tmp, newText, ct);
            File.Move(tmp, file.Value, overwrite: true);
        }

        var fix = new StyleFix("IDE0055", 1, origText, newText);
        return new StyleFixResult(file.Value, dryRun, [fix], diff, []);
    }

    public async Task<StyleConfig> ShowAsync(FilePath file, CancellationToken ct = default)
    {
        // Walk up from the file to find .editorconfig
        var dir = Path.GetDirectoryName(file.Value);
        string? editorConfigPath = null;
        while (dir != null)
        {
            var candidate = Path.Combine(dir, ".editorconfig");
            if (File.Exists(candidate)) { editorConfigPath = candidate; break; }
            dir = Directory.GetParent(dir)?.FullName;
        }

        if (editorConfigPath is null)
            return new StyleConfig(null, false, []);

        // Parse .editorconfig for C# style rules
        var rules = new List<StyleRule>();
        var lines = await File.ReadAllLinesAsync(editorConfigPath, ct);
        bool inCsharpSection = false;

        foreach (var line in lines)
        {
            var trimmed = line.Trim();
            if (trimmed.StartsWith("["))
                inCsharpSection = trimmed.Contains("*.cs") || trimmed == "[*]";

            if (!inCsharpSection) continue;
            if (trimmed.StartsWith("#") || !trimmed.Contains('=')) continue;

            var parts = trimmed.Split('=', 2);
            if (parts.Length != 2) continue;

            var key = parts[0].Trim();
            var value = parts[1].Trim();

            // Map known rules
            if (key.StartsWith("dotnet_naming") || key.StartsWith("csharp_style") || key.StartsWith("dotnet_style"))
            {
                var (ruleId, category, description) = MapEditorConfigRule(key);
                var severity = value.Contains("error") ? DomainSeverity.Error
                    : value.Contains("warning") ? DomainSeverity.Warning
                    : DomainSeverity.Info;
                rules.Add(new StyleRule(ruleId, category, description, severity, $"{key} = {value}"));
            }
        }

        return new StyleConfig(editorConfigPath, true, rules);
    }

    private static (string RuleId, string Category, string Description) MapEditorConfigRule(string key)
    {
        if (key.StartsWith("dotnet_naming")) return ("IDE1006", "Naming", "Naming rule violation");
        if (key.Contains("var"))           return ("IDE0007", "Style",  "Use 'var' preference");
        if (key.Contains("braces"))        return ("IDE0011", "Style",  "Add braces");
        if (key.Contains("this"))          return ("IDE0003", "Style",  "'this.' qualification");
        return ("IDE0000", "Style", key);
    }

    private static StyleViolation MapViolation(RoslynDiagnostic d)
    {
        var loc = d.Location.GetLineSpan();
        return new StyleViolation(
            RuleId: d.Id,
            Category: d.Descriptor.Category,
            Message: d.GetMessage(),
            File: loc.IsValid ? loc.Path : "",
            Line: loc.IsValid ? loc.StartLinePosition.Line + 1 : 1,
            Column: loc.IsValid ? loc.StartLinePosition.Character + 1 : 1,
            Severity: MapSeverity(d.Severity),
            SuggestedFix: null);
    }

    private static DomainSeverity MapSeverity(RoslynSeverity s) => s switch
    {
        RoslynSeverity.Error   => DomainSeverity.Error,
        RoslynSeverity.Warning => DomainSeverity.Warning,
        RoslynSeverity.Info    => DomainSeverity.Info,
        _ => DomainSeverity.Hidden
    };

    private static string ComputeDiff(string original, string updated)
    {
        var origLines = original.Split('\n');
        var newLines  = updated.Split('\n');
        var sb = new System.Text.StringBuilder();
        int maxLines = Math.Max(origLines.Length, newLines.Length);
        for (int i = 0; i < Math.Min(maxLines, 20); i++)
        {
            var o = i < origLines.Length ? origLines[i] : "";
            var n = i < newLines.Length  ? newLines[i]  : "";
            if (o != n) { sb.AppendLine($"-{o}"); sb.AppendLine($"+{n}"); }
        }
        return sb.ToString();
    }
}
