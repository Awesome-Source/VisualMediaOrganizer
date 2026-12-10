using VisualMediaOrganizer.Domain.Common;
using VisualMediaOrganizer.Domain.Media;
using VisualMediaOrganizer.Infrastructure.Database.Queries;

namespace VisualMediaOrganizer.Api.Common;

/// <summary>Parses query-string values that minimal API binding leaves as strings. Invalid values answer 400.</summary>
public static class QueryParsing
{
    /// <summary>Parses an enum value case-insensitively; null for an empty value.</summary>
    public static T? Enum<T>(string? value, string parameterName)
        where T : struct, System.Enum
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        if (System.Enum.TryParse<T>(value, ignoreCase: true, out var parsed) && System.Enum.IsDefined(parsed))
        {
            return parsed;
        }

        throw new DomainValidationException(
            $"'{value}' is not a valid value for '{parameterName}'. Use one of: {string.Join(", ", System.Enum.GetNames<T>().Select(n => n.ToLowerInvariant()))}.");
    }

    /// <summary>Parses <c>sort=timestamp|name|size</c> and <c>dir=asc|desc</c> (defaults: timestamp, asc).</summary>
    public static ListSort Sort(string? sort, string? dir)
    {
        return new ListSort(
            Enum<SortField>(sort, "sort") ?? SortField.Timestamp,
            Enum<SortDirection>(dir, "dir") ?? SortDirection.Asc);
    }

    /// <summary>Parses <c>size=small|large</c> (default small).</summary>
    public static ThumbnailSize ParseThumbnailSize(string? size)
    {
        return Enum<ThumbnailSize>(size, "size") ?? ThumbnailSize.Small;
    }
}
