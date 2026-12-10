namespace VisualMediaOrganizer.Infrastructure.Database.Queries;

/// <summary>One page of a keyset-paged list; <see cref="Next"/> is the position to continue after, null on the last page.</summary>
public sealed record KeysetResult<T>(IReadOnlyList<T> Items, KeysetPosition? Next, int TotalCount);

/// <summary>One page of an offset-paged list.</summary>
public sealed record OffsetResult<T>(IReadOnlyList<T> Items, int TotalCount);

/// <summary>Previous and next item of the viewer within the current filter and sort order.</summary>
public sealed record NeighborIds(int? PreviousId, int? NextId);

/// <summary>The requested items that still match a filter, in sort order, with the total count of the whole filter.</summary>
public sealed record LookupResult<T>(IReadOnlyList<T> Items, int TotalCount);
