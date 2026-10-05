namespace Glazion.Application.Common;

public sealed record PagedResult<T>(
    IReadOnlyCollection<T> Items,
    int TotalCount,
    string? NextCursor);
