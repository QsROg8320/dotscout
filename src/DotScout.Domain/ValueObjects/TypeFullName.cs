namespace DotScout.Domain.ValueObjects;

public record TypeFullName
{
    public string Value { get; }

    public TypeFullName(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new ArgumentException("TypeFullName cannot be null or empty.", nameof(value));
        Value = value;
    }

    public static implicit operator string(TypeFullName t) => t.Value;
    public static implicit operator TypeFullName(string s) => new(s);

    public override string ToString() => Value;
}
