namespace DotScout.Domain.ValueObjects;

public record SymbolName
{
    public string Value { get; }

    public SymbolName(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new ArgumentException("SymbolName cannot be null or empty.", nameof(value));
        Value = value;
    }

    public static implicit operator string(SymbolName s) => s.Value;
    public static implicit operator SymbolName(string s) => new(s);

    public override string ToString() => Value;
}
