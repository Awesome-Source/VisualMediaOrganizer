using VisualMediaOrganizer.Domain.Common;

namespace VisualMediaOrganizer.Infrastructure.Database.Queries;

/// <summary>
/// LIKE patterns against search-key columns: the query is normalized like the keys (<see cref="SearchKey"/>)
/// and the LIKE wildcards are escaped. Use with <see cref="EscapeClause"/>.
/// </summary>
public static class LikePattern
{
    public const string EscapeClause = "ESCAPE '\\'";

    /// <summary>Contains match: scans.</summary>
    public static string Contains(string text)
    {
        return "%" + EscapeWildcards(SearchKey.From(text.Trim())) + "%";
    }

    /// <summary>Prefix match: can use the index.</summary>
    public static string Prefix(string text)
    {
        return EscapeWildcards(SearchKey.From(text.Trim())) + "%";
    }

    private static string EscapeWildcards(string value)
    {
        return value.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");
    }
}
