using Apollo.Core.Interfaces;

namespace VisualMediaOrganizer.Infrastructure.Database.Queries;

/// <summary>
/// A collection with its item counts and the item used as cover (the earliest by file timestamp), with its SHA-256
/// for the thumbnail URL.
/// </summary>
public sealed record CollectionListItem(int Id, int Year, string Name, int ItemCount, int FullyProcessedCount, int? CoverMediaId, string? CoverSha256);

/// <summary>Lists collections with their counts.</summary>
public sealed class CollectionQueryRepository
{
    public List<CollectionListItem> List(IWithinTransactionExecutor tx, int? year)
    {
        return tx.ExecuteQuery(
            """
            SELECT c.Id, c.Year, c.Name,
                (SELECT COUNT(*) FROM MediaItem m WHERE m.CollectionId = c.Id) AS ItemCount,
                (SELECT COUNT(*) FROM MediaItem m WHERE m.CollectionId = c.Id AND m.IsFullyProcessed = 1) AS FullyProcessedCount,
                cover.Id AS CoverMediaId, cover.Sha256 AS CoverSha256
            FROM Collection c
            LEFT JOIN MediaItem cover ON cover.Id =
                (SELECT m.Id FROM MediaItem m WHERE m.CollectionId = c.Id ORDER BY m.FileTimestampUtcTicks, m.Id LIMIT 1)
            WHERE @Year IS NULL OR c.Year = @Year
            ORDER BY c.Year DESC, c.NormalizedName
            """,
            r => new CollectionListItem(
                r.GetInt("Id"),
                r.GetInt("Year"),
                r.GetString("Name"),
                r.GetInt("ItemCount"),
                r.GetInt("FullyProcessedCount"),
                r.GetNullableInt("CoverMediaId"),
                r.GetNullableString("CoverSha256")),
            new Dictionary<string, object?> { ["@Year"] = year });
    }
}
