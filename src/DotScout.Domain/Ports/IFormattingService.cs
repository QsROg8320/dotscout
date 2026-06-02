using DotScout.Domain.ValueObjects;

namespace DotScout.Domain.Ports;

public interface IFormattingService
{
    Task<(string FormattedContent, int Changes)> FormatFileAsync(FilePath path, CancellationToken ct = default);
}
