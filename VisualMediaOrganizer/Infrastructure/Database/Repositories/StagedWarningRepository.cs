using Apollo.Core.Interfaces;
using VisualMediaOrganizer.Domain.Staging;

namespace VisualMediaOrganizer.Infrastructure.Database.Repositories;

/// <summary>Write-side access to StagedWarning.</summary>
public sealed class StagedWarningRepository
{
    /// <param name="stagedItemId">The staged item the warning belongs to, or null for files that were not staged.</param>
    public void Insert(IWithinTransactionExecutor tx, int pendingImportId, int? stagedItemId, StagingWarning warning)
    {
        tx.ExecuteNonQuery(
            """
            INSERT INTO StagedWarning (PendingImportId, StagedItemId, FullPath, Kind, Message)
            VALUES (@PendingImportId, @StagedItemId, @FullPath, @Kind, @Message)
            """,
            new Dictionary<string, object?>
            {
                ["@PendingImportId"] = pendingImportId,
                ["@StagedItemId"] = stagedItemId,
                ["@FullPath"] = warning.FullPath,
                ["@Kind"] = DbEnum.Text(warning.Kind),
                ["@Message"] = warning.Message,
            });
    }

    public List<(int? StagedItemId, StagingWarning Warning)> GetAll(IWithinTransactionExecutor tx)
    {
        return tx.ExecuteQuery(
            "SELECT StagedItemId, FullPath, Kind, Message FROM StagedWarning ORDER BY Id",
            r => (r.GetNullableInt("StagedItemId"),
                new StagingWarning(r.GetString("FullPath"), DbEnum.Parse<StagedWarningKind>(r.GetString("Kind")), r.GetString("Message"))));
    }
}
