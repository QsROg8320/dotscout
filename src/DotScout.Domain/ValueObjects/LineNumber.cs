namespace DotScout.Domain.ValueObjects;

public record LineNumber
{
    public int Value { get; }

    public LineNumber(int value)
    {
        if (value < 1)
            throw new ArgumentOutOfRangeException(nameof(value), "LineNumber must be greater than zero.");
        Value = value;
    }

    public static implicit operator int(LineNumber n) => n.Value;

    public override string ToString() => Value.ToString();
}
