using Apollo.Core.Interfaces;
using VisualMediaOrganizer.Domain.Tags;

namespace VisualMediaOrganizer.Infrastructure.Database.Repositories;

/// <summary>
/// Set-based changes of the tags and "none" flags on the items of a selection. The callers recount item counters
/// and tag usage counts in the same transaction.
/// </summary>
public sealed class MediaTagRepository
{
    /// <summary>The distinct tag ids carried by the items of the selection.</summary>
    public List<int> TagIdsOnSelection(IWithinTransactionExecutor tx, TagKind kind, int selectionId)
    {
        return tx.ExecuteQuery(
            $"SELECT DISTINCT j.TagId AS TagId FROM {TagTables.JoinTable(kind)} j WHERE j.MediaItemId IN ({SelectionWriter.ItemIds})",
            r => r.GetInt("TagId"),
            SelectionWriter.Parameters(selectionId));
    }

    public void AddToSelection(IWithinTransactionExecutor tx, TagKind kind, int selectionId, int tagId)
    {
        var parameters = SelectionWriter.Parameters(selectionId);
        parameters["@TagId"] = tagId;
        tx.ExecuteNonQuery(
            $"INSERT OR IGNORE INTO {TagTables.JoinTable(kind)} (MediaItemId, TagId) SELECT ItemId, @TagId FROM SelectionItem WHERE SelectionId = @SelectionId",
            parameters);
    }

    public void RemoveFromSelection(IWithinTransactionExecutor tx, TagKind kind, int selectionId, int tagId)
    {
        var parameters = SelectionWriter.Parameters(selectionId);
        parameters["@TagId"] = tagId;
        tx.ExecuteNonQuery(
            $"DELETE FROM {TagTables.JoinTable(kind)} WHERE TagId = @TagId AND MediaItemId IN ({SelectionWriter.ItemIds})",
            parameters);
    }

    /// <summary>Removes every tag of the kind from the items of the selection.</summary>
    public void RemoveAllFromSelection(IWithinTransactionExecutor tx, TagKind kind, int selectionId)
    {
        tx.ExecuteNonQuery(
            $"DELETE FROM {TagTables.JoinTable(kind)} WHERE MediaItemId IN ({SelectionWriter.ItemIds})",
            SelectionWriter.Parameters(selectionId));
    }

    /// <summary>Sets or clears the "none" flag of the kind (NoLabel / NoPerson / NoLocation) on the items of the selection.</summary>
    public void SetNoneOnSelection(IWithinTransactionExecutor tx, TagKind kind, int selectionId, bool value)
    {
        var parameters = SelectionWriter.Parameters(selectionId);
        parameters["@Value"] = value;
        tx.ExecuteNonQuery(
            $"UPDATE MediaItem SET {TagTables.NoneColumn(kind)} = @Value WHERE Id IN ({SelectionWriter.ItemIds})",
            parameters);
    }

    /// <summary>Recomputes the counter column of the kind on the items of the selection and touches UpdatedAtUtc.</summary>
    public void RecountItems(IWithinTransactionExecutor tx, TagKind kind, int selectionId, DateTime nowUtc)
    {
        var parameters = SelectionWriter.Parameters(selectionId);
        DbTime.Add(parameters, "@UpdatedAtUtc", nowUtc);
        var join = TagTables.JoinTable(kind);
        tx.ExecuteNonQuery(
            $"""
            UPDATE MediaItem SET
                {TagTables.CountColumn(kind)} = (SELECT COUNT(*) FROM {join} WHERE {join}.MediaItemId = MediaItem.Id),
                UpdatedAtUtcTicks = @UpdatedAtUtcTicks, UpdatedAtUtcIso = @UpdatedAtUtcIso
            WHERE Id IN ({SelectionWriter.ItemIds})
            """,
            parameters);
    }

    /// <summary>Adds the target tag to every item carrying the source tag (merge).</summary>
    public void CopyTagToItemsCarrying(IWithinTransactionExecutor tx, TagKind kind, int sourceTagId, int targetTagId)
    {
        var join = TagTables.JoinTable(kind);
        tx.ExecuteNonQuery(
            $"INSERT OR IGNORE INTO {join} (MediaItemId, TagId) SELECT MediaItemId, @TargetTagId FROM {join} WHERE TagId = @SourceTagId",
            new Dictionary<string, object?> { ["@SourceTagId"] = sourceTagId, ["@TargetTagId"] = targetTagId });
    }

    /// <summary>Query for <see cref="SelectionWriter.CreateFromQuery"/>: the items carrying a tag (@TagId).</summary>
    public static string ItemsCarryingTagQuery(TagKind kind)
    {
        return $"SELECT MediaItemId AS ItemId FROM {TagTables.JoinTable(kind)} WHERE TagId = @TagId";
    }
}
