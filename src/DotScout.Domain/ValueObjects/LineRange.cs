namespace DotScout.Domain.ValueObjects;

public record LineRange
{
    public LineNumber From { get; init; }
    public LineNumber To { get; init; }

    public LineRange(LineNumber from, LineNumber to)
    {
        if (to.Value < from.Value)
            throw new ArgumentException("To must be >= From");
        From = from;
        To = to;
    }

    public bool Contains(LineNumber line) => line.Value >= From.Value && line.Value <= To.Value;
    public int Length => To.Value - From.Value + 1;
}
