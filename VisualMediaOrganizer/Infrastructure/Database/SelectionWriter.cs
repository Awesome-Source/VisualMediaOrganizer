using System.Globalization;
using Apollo.Core.Interfaces;

namespace VisualMediaOrganizer.Infrastructure.Database;

/// <summary>
/// Stores the ids of a bulk action in the Selection tables, so large selections never end up in an IN (...) list.
/// Used inside the action's transaction; the selection is deleted at the end of the action.
/// </summary>
public static class SelectionWriter
{
    public const int BatchSize = 500;

    /// <summary>Subquery returning the item ids of the selection bound to @SelectionId.</summary>
    public const string ItemIds = "SELECT ItemId FROM SelectionItem WHERE SelectionId = @SelectionId";

    public static int Create(IWithinTransactionExecutor tx, IEnumerable<int> ids, DateTime nowUtc)
    {
        var selectionId = InsertSelection(tx, nowUtc);
        foreach (var chunk in ids.Distinct().Chunk(BatchSize))
        {
            var values = string.Join(
                ",",
                chunk.Select(id => string.Create(CultureInfo.InvariantCulture, $"({selectionId},{id})")));
            tx.ExecuteNonQuery($"INSERT OR IGNORE INTO SelectionItem (SelectionId, ItemId) VALUES {values}");
        }

        return selectionId;
    }

    /// <summary>Creates a selection from a query that returns one integer column named ItemId.</summary>
    public static int CreateFromQuery(
        IWithinTransactionExecutor tx,
        string itemIdQuery,
        Dictionary<string, object?> parameters,
        DateTime nowUtc)
    {
        var selectionId = InsertSelection(tx, nowUtc);
        var allParameters = new Dictionary<string, object?>(parameters) { ["@NewSelectionId"] = selectionId };
        tx.ExecuteNonQuery(
            $"INSERT OR IGNORE INTO SelectionItem (SelectionId, ItemId) SELECT @NewSelectionId, q.ItemId FROM ({itemIdQuery}) q",
            allParameters);
        return selectionId;
    }

    public static void Delete(IWithinTransactionExecutor tx, int selectionId)
    {
        tx.ExecuteNonQuery("DELETE FROM Selection WHERE Id = @Id", new Dictionary<string, object?> { ["@Id"] = selectionId });
    }

    /// <summary>Deletes leftover selections (startup recovery).</summary>
    public static void DeleteAll(IWithinTransactionExecutor tx)
    {
        tx.ExecuteNonQuery("DELETE FROM Selection");
    }

    public static Dictionary<string, object?> Parameters(int selectionId)
    {
        return new Dictionary<string, object?> { ["@SelectionId"] = selectionId };
    }

    private static int InsertSelection(IWithinTransactionExecutor tx, DateTime nowUtc)
    {
        var parameters = new Dictionary<string, object?>();
        DbTime.Add(parameters, "@CreatedUtc", nowUtc);
        return tx.ExecuteQuery(
            "INSERT INTO Selection (CreatedUtcTicks, CreatedUtcIso) VALUES (@CreatedUtcTicks, @CreatedUtcIso) RETURNING Id",
            r => r.GetInt("Id"),
            parameters)[0];
    }
}
