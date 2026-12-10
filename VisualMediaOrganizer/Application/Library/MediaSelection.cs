using Apollo.Core.Interfaces;
using VisualMediaOrganizer.Domain.Common;
using VisualMediaOrganizer.Infrastructure.Database;

namespace VisualMediaOrganizer.Application.Library;

/// <summary>Puts the ids of a library bulk action into the Selection table and checks that all of them exist.</summary>
public static class MediaSelection
{
    public static void RequireIds(IReadOnlyCollection<int>? ids)
    {
        if (ids == null || ids.Count == 0)
        {
            throw new DomainValidationException("No items were selected.");
        }
    }

    /// <summary>Creates the selection; throws <see cref="NotFoundException"/> listing ids that are not library items.</summary>
    public static int Create(IWithinTransactionExecutor tx, IReadOnlyCollection<int> ids, DateTime nowUtc)
    {
        RequireIds(ids);
        var selectionId = SelectionWriter.Create(tx, ids, nowUtc);
        var missing = tx.ExecuteQuery(
            """
            SELECT si.ItemId FROM SelectionItem si LEFT JOIN MediaItem m ON m.Id = si.ItemId
            WHERE si.SelectionId = @SelectionId AND m.Id IS NULL ORDER BY si.ItemId
            """,
            r => r.GetInt("ItemId"),
            SelectionWriter.Parameters(selectionId));

        if (missing.Count > 0)
        {
            throw new NotFoundException("Some selected items are not in the library.", missing);
        }

        return selectionId;
    }
}
