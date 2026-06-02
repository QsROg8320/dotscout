namespace DotScout.Domain.ValueObjects;

public record Pagination
{
    public int Offset { get; init; }
    public int Limit { get; init; }

    public Pagination(int offset = 0, int limit = 50)
    {
        if (offset < 0) throw new ArgumentOutOfRangeException(nameof(offset));
        if (limit < 1 || limit > 500) throw new ArgumentOutOfRangeException(nameof(limit));
        Offset = offset;
        Limit = limit;
    }

    public static Pagination Default => new(0, 50);
    public int NextOffset => Offset + Limit;
}
