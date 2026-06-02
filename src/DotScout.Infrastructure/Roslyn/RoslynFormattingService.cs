using DotScout.Domain.Ports;
using DotScout.Domain.ValueObjects;
using Microsoft.CodeAnalysis.Formatting;

namespace DotScout.Infrastructure.Roslyn;

internal sealed class RoslynFormattingService : IFormattingService
{
    private readonly RoslynWorkspaceProvider _workspace;

    public RoslynFormattingService(RoslynWorkspaceProvider workspace)
        => _workspace = workspace;

    public async Task<(string FormattedContent, int Changes)> FormatFileAsync(
        FilePath path, CancellationToken ct = default)
    {
        var solution = await _workspace.GetSolutionAsync(ct);
        var document = solution.Projects
            .SelectMany(p => p.Documents)
            .FirstOrDefault(d => string.Equals(d.FilePath, path.Value, StringComparison.OrdinalIgnoreCase))
            ?? throw new FileNotFoundException(
                $"File '{path.Value}' not found in the loaded workspace.");

        var originalText = (await document.GetTextAsync(ct)).ToString();
        var formatted = await Formatter.FormatAsync(document, cancellationToken: ct);
        var newText = (await formatted.GetTextAsync(ct)).ToString();

        int changes = 0;
        if (originalText != newText)
        {
            var origLines = originalText.Split('\n');
            var newLines = newText.Split('\n');
            changes = origLines.Zip(newLines).Count(pair => pair.First != pair.Second)
                    + Math.Abs(origLines.Length - newLines.Length);
        }

        return (newText, changes);
    }
}
