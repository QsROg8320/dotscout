namespace DotScout.Application.Common;

public record PagedResult<T>(IReadOnlyList<T> Items, int Total, int Offset, int Limit);
