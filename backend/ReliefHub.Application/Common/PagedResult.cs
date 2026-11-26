namespace ReliefHub.Application.Common;

/// <summary>Standard paginated result returned by application list queries.</summary>
public record PagedResult<T>(IReadOnlyList<T> Items, int TotalCount, int Page, int PageSize)
{
    public int TotalPages => PageSize <= 0 ? 0 : (int)Math.Ceiling(TotalCount / (double)PageSize);
}

/// <summary>Shared pagination normalization helper (clamps pageSize between 1 and 500).</summary>
public static class PaginationHelper
{
    public const int DefaultPageSize = 100;
    public const int MaxPageSize = 500;

    public static (int Page, int PageSize) Normalize(int page, int pageSize)
    {
        var p = page < 1 ? 1 : page;
        var ps = pageSize < 1 ? DefaultPageSize : Math.Min(pageSize, MaxPageSize);
        return (p, ps);
    }
}
