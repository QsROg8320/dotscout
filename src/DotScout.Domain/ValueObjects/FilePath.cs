namespace DotScout.Domain.ValueObjects;

public record FilePath
{
    public string Value { get; }

    public FilePath(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new ArgumentException("FilePath cannot be null or empty.", nameof(value));
        // Resolve relative paths to absolute using the process current directory.
        // This ensures consistent behaviour whether the caller passes
        // "Direction.cs", ".\Direction.cs", or a full absolute path.
        Value = Path.GetFullPath(value);
    }

    public static implicit operator string(FilePath fp) => fp.Value;
    public static implicit operator FilePath(string s) => new(s);

    public override string ToString() => Value;
}
