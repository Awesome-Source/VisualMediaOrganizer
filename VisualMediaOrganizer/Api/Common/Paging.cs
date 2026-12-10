namespace VisualMediaOrganizer.Api.Common;

/// <summary>Page sizes: default 100, maximum 500. Pages are 1-based.</summary>
public static class Paging
{
    public const int DefaultPageSize = 100;
    public const int MaxPageSize = 500;

    public static int PageSize(int? requested)
    {
        return requested is null or < 1 ? DefaultPageSize : Math.Min(requested.Value, MaxPageSize);
    }

    public static int Page(int? requested)
    {
        return requested is null or < 1 ? 1 : requested.Value;
    }
}

/// <summary>A keyset-paged response: the items, the opaque cursor of the next page (null on the last page) and the total count.</summary>
public sealed record KeysetPageResponse<T>(IReadOnlyList<T> Items, string? NextCursor, int TotalCount);

/// <summary>An offset-paged response.</summary>
public sealed record OffsetPageResponse<T>(IReadOnlyList<T> Items, int TotalCount, int Page, int PageSize);

/// <summary>Response of endpoints that start a background job.</summary>
public sealed record JobStartedResponse(int JobId);

/// <summary>Request body of bulk actions that only carry ids.</summary>
public sealed record IdsRequest(IReadOnlyList<int>? Ids);
