using Apollo.Core.Interfaces;
using VisualMediaOrganizer.Domain.Tags;
using VisualMediaOrganizer.Infrastructure.Database.Repositories;

namespace VisualMediaOrganizer.Infrastructure.Database.Queries;

/// <summary>Lookup lists of labels, people and locations.</summary>
public sealed class TagQueryRepository
{
    public const int RecentCount = 10;
    public const int AutocompleteCount = 20;

    /// <summary>The most recently used tags.</summary>
    public List<Tag> Recent(IWithinTransactionExecutor tx, TagKind kind)
    {
        return tx.ExecuteQuery(
            $"SELECT * FROM {TagTables.TagTable(kind)} WHERE LastUsedUtcTicks IS NOT NULL ORDER BY LastUsedUtcTicks DESC, Id DESC LIMIT @Limit",
            r => TagRepository.Map(r, kind),
            new Dictionary<string, object?> { ["@Limit"] = RecentCount });
    }

    /// <summary>Tags whose name key starts with the query first, then those containing it.</summary>
    public List<Tag> Autocomplete(IWithinTransactionExecutor tx, TagKind kind, string? query)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return [];
        }

        return tx.ExecuteQuery(
            $"""
            SELECT * FROM {TagTables.TagTable(kind)}
            WHERE NameKey LIKE @Contains {LikePattern.EscapeClause}
            ORDER BY CASE WHEN NameKey LIKE @Prefix {LikePattern.EscapeClause} THEN 0 ELSE 1 END, NameKey, Id
            LIMIT @Limit
            """,
            r => TagRepository.Map(r, kind),
            new Dictionary<string, object?>
            {
                ["@Contains"] = LikePattern.Contains(query),
                ["@Prefix"] = LikePattern.Prefix(query),
                ["@Limit"] = AutocompleteCount,
            });
    }

    /// <summary>The management list, offset paged (page is 1-based).</summary>
    public OffsetResult<Tag> List(IWithinTransactionExecutor tx, TagKind kind, string? query, int page, int pageSize)
    {
        var table = TagTables.TagTable(kind);
        var parameters = new Dictionary<string, object?>
        {
            ["@Query"] = string.IsNullOrWhiteSpace(query) ? null : LikePattern.Contains(query),
            ["@Take"] = pageSize,
            ["@Skip"] = (page - 1) * pageSize,
        };
        var condition = $"(@Query IS NULL OR NameKey LIKE @Query {LikePattern.EscapeClause})";

        var items = tx.ExecuteQuery(
            $"SELECT * FROM {table} WHERE {condition} ORDER BY NameKey, Id LIMIT @Take OFFSET @Skip",
            r => TagRepository.Map(r, kind),
            parameters);
        var total = tx.ExecuteQuery($"SELECT COUNT(*) AS C FROM {table} WHERE {condition}", r => r.GetInt("C"), parameters)[0];
        return new OffsetResult<Tag>(items, total);
    }
}
