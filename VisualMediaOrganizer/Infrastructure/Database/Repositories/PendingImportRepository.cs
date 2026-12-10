using Apollo.Core.Interfaces;
using VisualMediaOrganizer.Domain.Staging;

namespace VisualMediaOrganizer.Infrastructure.Database.Repositories;

/// <summary>Access to the single PendingImport row. Deleting it cascades to all staging rows.</summary>
public sealed class PendingImportRepository
{
    public const int SingletonId = 1;

    public PendingImport? Get(IWithinTransactionExecutor tx)
    {
        return tx.ExecuteQuery("SELECT * FROM PendingImport", Map).FirstOrDefault();
    }

    public bool Exists(IWithinTransactionExecutor tx)
    {
        return tx.ExecuteQuery("SELECT 1 AS X FROM PendingImport", r => r.GetInt("X")).Count > 0;
    }

    public PendingImport Insert(IWithinTransactionExecutor tx, string rootPath, bool isPrestructured, int scanJobId, DateTime nowUtc)
    {
        var parameters = new Dictionary<string, object?>
        {
            ["@Id"] = SingletonId,
            ["@Status"] = DbEnum.Text(PendingImportStatus.Scanning),
            ["@RootPath"] = rootPath,
            ["@IsPrestructured"] = isPrestructured,
            ["@ScanJobId"] = scanJobId,
        };
        DbTime.Add(parameters, "@CreatedUtc", nowUtc);
        return tx.ExecuteQuery(
            """
            INSERT INTO PendingImport (Id, CreatedUtcTicks, CreatedUtcIso, Status, RootPath, IsPrestructured, ScanJobId)
            VALUES (@Id, @CreatedUtcTicks, @CreatedUtcIso, @Status, @RootPath, @IsPrestructured, @ScanJobId)
            RETURNING *
            """,
            Map,
            parameters)[0];
    }

    public void SetStatus(IWithinTransactionExecutor tx, PendingImportStatus status)
    {
        tx.ExecuteNonQuery(
            "UPDATE PendingImport SET Status = @Status",
            new Dictionary<string, object?> { ["@Status"] = DbEnum.Text(status) });
    }

    public void SetImporting(IWithinTransactionExecutor tx, int importJobId)
    {
        tx.ExecuteNonQuery(
            "UPDATE PendingImport SET Status = @Status, ImportJobId = @ImportJobId",
            new Dictionary<string, object?>
            {
                ["@Status"] = DbEnum.Text(PendingImportStatus.Importing),
                ["@ImportJobId"] = importJobId,
            });
    }

    /// <summary>Deletes the pending import together with all its staging rows.</summary>
    public void Delete(IWithinTransactionExecutor tx)
    {
        tx.ExecuteNonQuery("DELETE FROM PendingImport");
    }

    public static PendingImport Map(IRowParser row)
    {
        return new PendingImport(
            row.GetInt("Id"),
            DbTime.Read(row, "CreatedUtc"),
            DbEnum.Parse<PendingImportStatus>(row.GetString("Status")),
            row.GetString("RootPath"),
            row.GetBool("IsPrestructured"),
            row.GetInt("ScanJobId"),
            row.GetNullableInt("ImportJobId"));
    }
}
