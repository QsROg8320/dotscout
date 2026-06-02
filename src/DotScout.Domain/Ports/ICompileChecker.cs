using DotScout.Domain.Entities;
using DotScout.Domain.Enums;
using DotScout.Domain.ValueObjects;

namespace DotScout.Domain.Ports;

public interface ICompileChecker
{
    Task<IReadOnlyList<CompileDiagnostic>> CheckProjectAsync(
        DiagnosticSeverity minSeverity = DiagnosticSeverity.Warning,
        CancellationToken ct = default);

    Task<IReadOnlyList<CompileDiagnostic>> CheckFileAsync(
        FilePath file, string content,
        CancellationToken ct = default);
}
