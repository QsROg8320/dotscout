using DotScout.Domain.Entities;
using DotScout.Domain.Enums;
using DotScout.Domain.ValueObjects;

namespace DotScout.Domain.Ports;

public interface IStyleAnalyzer
{
    /// <summary>Set after the most recent <see cref="CheckAsync"/> call.</summary>
    bool LastCheckFoundEditorConfig { get; }

    /// <summary>Set after the most recent <see cref="CheckAsync"/> call.</summary>
    bool LastCheckFoundAnalyzers { get; }

    Task<IReadOnlyList<StyleViolation>> CheckAsync(FilePath? file, DiagnosticSeverity minSeverity, Pagination pagination, CancellationToken ct = default);
    Task<StyleFixResult> FixAsync(FilePath file, bool dryRun, CancellationToken ct = default);
    Task<StyleConfig> ShowAsync(FilePath file, CancellationToken ct = default);
}
