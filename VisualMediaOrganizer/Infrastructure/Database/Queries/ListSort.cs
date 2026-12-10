namespace VisualMediaOrganizer.Infrastructure.Database.Queries;

public enum SortField
{
    Timestamp,
    Name,
    Size
}

public enum SortDirection
{
    Asc,
    Desc
}

/// <summary>The sort order of a grid: file timestamp, file name key or size; the Id is always the tiebreaker.</summary>
public sealed record ListSort(SortField Field, SortDirection Direction)
{
    public static ListSort Default { get; } = new(SortField.Timestamp, SortDirection.Asc);
}
