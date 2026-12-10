using Apollo.Core.Interfaces;
using VisualMediaOrganizer.Domain.Media;
using VisualMediaOrganizer.Domain.Staging;

namespace VisualMediaOrganizer.Infrastructure.Database.Repositories;

/// <summary>Write-side access to StagedItem and StagedSourceFile.</summary>
public sealed class StagedItemRepository
{
    private const string Select = "SELECT s.* FROM StagedItem s";

    public int Insert(
        IWithinTransactionExecutor tx,
        int pendingImportId,
        MediaFileData file,
        StagingClassification classification,
        AggregatedStagedItem detection)
    {
        var parameters = MediaFileDataSql.Parameters(file);
        parameters["@PendingImportId"] = pendingImportId;
        parameters["@Kind"] = DbEnum.Text(classification.Kind);
        parameters["@Decision"] = DbEnum.Text(classification.Decision);
        parameters["@CollectionId"] = classification.CollectionId;
        parameters["@DetectedYear"] = detection.DetectedYear;
        parameters["@DetectedCollectionName"] = detection.DetectedCollectionName;
        parameters["@HasYearConflict"] = detection.HasYearConflict;
        parameters["@IsBrowserUnsupported"] = detection.IsBrowserUnsupported;

        return tx.ExecuteQuery(
            $"""
            INSERT INTO StagedItem (PendingImportId, {MediaFileDataSql.Columns}, FileNameKey, Kind, Decision, CollectionId,
                DetectedYear, DetectedCollectionName, HasYearConflict, IsBrowserUnsupported)
            VALUES (@PendingImportId, {MediaFileDataSql.Values}, @FileNameKey, @Kind, @Decision, @CollectionId,
                @DetectedYear, @DetectedCollectionName, @HasYearConflict, @IsBrowserUnsupported)
            RETURNING Id
            """,
            r => r.GetInt("Id"),
            parameters)[0];
    }

    public void InsertSourceFile(IWithinTransactionExecutor tx, int stagedItemId, string fullPath)
    {
        tx.ExecuteNonQuery(
            "INSERT INTO StagedSourceFile (StagedItemId, FullPath) VALUES (@StagedItemId, @FullPath)",
            new Dictionary<string, object?> { ["@StagedItemId"] = stagedItemId, ["@FullPath"] = fullPath });
    }

    public StagedItem? GetById(IWithinTransactionExecutor tx, int id)
    {
        return tx.ExecuteQuery($"{Select} WHERE s.Id = @Id", Map, Id(id)).FirstOrDefault();
    }

    public List<StagedItem> GetBySelection(IWithinTransactionExecutor tx, int selectionId)
    {
        return tx.ExecuteQuery(
            $"{Select} JOIN SelectionItem si ON si.ItemId = s.Id WHERE si.SelectionId = @SelectionId ORDER BY s.Id",
            Map,
            SelectionWriter.Parameters(selectionId));
    }

    public List<StagedItem> GetByDecision(IWithinTransactionExecutor tx, StagingDecision decision)
    {
        return tx.ExecuteQuery(
            $"{Select} WHERE s.Decision = @Decision AND s.Kind <> 'AlreadyInLibrary' ORDER BY s.Id",
            Map,
            new Dictionary<string, object?> { ["@Decision"] = DbEnum.Text(decision) });
    }

    public List<int> GetIdsByDecision(IWithinTransactionExecutor tx, StagingDecision decision)
    {
        return tx.ExecuteQuery(
            "SELECT Id FROM StagedItem WHERE Decision = @Decision AND Kind <> 'AlreadyInLibrary' ORDER BY Id",
            r => r.GetInt("Id"),
            new Dictionary<string, object?> { ["@Decision"] = DbEnum.Text(decision) });
    }

    /// <summary>The source paths of an item, in the order they were stored (representative first).</summary>
    public List<string> GetSourcePaths(IWithinTransactionExecutor tx, int stagedItemId)
    {
        return tx.ExecuteQuery(
            "SELECT FullPath FROM StagedSourceFile WHERE StagedItemId = @Id ORDER BY Id",
            r => r.GetString("FullPath"),
            Id(stagedItemId));
    }

    public int CountAll(IWithinTransactionExecutor tx)
    {
        return Count(tx, "SELECT COUNT(*) AS C FROM StagedItem");
    }

    /// <summary>Items that need a decision (everything except AlreadyInLibrary).</summary>
    public int CountNeedingDecision(IWithinTransactionExecutor tx)
    {
        return Count(tx, "SELECT COUNT(*) AS C FROM StagedItem WHERE Kind <> 'AlreadyInLibrary'");
    }

    public int CountUndecided(IWithinTransactionExecutor tx)
    {
        return Count(tx, "SELECT COUNT(*) AS C FROM StagedItem WHERE Kind <> 'AlreadyInLibrary' AND Decision = 'Undecided'");
    }

    public int CountReferencingCollection(IWithinTransactionExecutor tx, int collectionId)
    {
        return tx.ExecuteQuery(
            "SELECT COUNT(*) AS C FROM StagedItem WHERE CollectionId = @CollectionId",
            r => r.GetInt("C"),
            new Dictionary<string, object?> { ["@CollectionId"] = collectionId })[0];
    }

    /// <summary>Collection decisions without a collection, or whose collection is missing or belongs to another year.</summary>
    public List<int> GetIdsWithInvalidCollectionDecision(IWithinTransactionExecutor tx)
    {
        return tx.ExecuteQuery(
            """
            SELECT s.Id FROM StagedItem s LEFT JOIN Collection c ON c.Id = s.CollectionId
            WHERE s.Decision = 'Collection' AND s.Kind <> 'AlreadyInLibrary'
                AND (s.CollectionId IS NULL OR c.Id IS NULL OR c.Year <> s.Year)
            ORDER BY s.Id
            """,
            r => r.GetInt("Id"));
    }

    public void SetDecisionOnSelection(IWithinTransactionExecutor tx, int selectionId, StagingDecision decision, int? collectionId)
    {
        var parameters = SelectionWriter.Parameters(selectionId);
        parameters["@Decision"] = DbEnum.Text(decision);
        parameters["@CollectionId"] = collectionId;
        tx.ExecuteNonQuery(
            $"""
            UPDATE StagedItem SET Decision = @Decision, CollectionId = @CollectionId
            WHERE Id IN ({SelectionWriter.ItemIds})
            """,
            parameters);
    }

    public void SetDecision(IWithinTransactionExecutor tx, int id, StagingDecision decision, int? collectionId)
    {
        var parameters = Id(id);
        parameters["@Decision"] = DbEnum.Text(decision);
        parameters["@CollectionId"] = collectionId;
        tx.ExecuteNonQuery(
            "UPDATE StagedItem SET Decision = @Decision, CollectionId = @CollectionId WHERE Id = @Id",
            parameters);
    }

    /// <summary>Saves an edited file timestamp; the year follows it and the folder-year conflict no longer applies.</summary>
    public void UpdateFileTimestamp(IWithinTransactionExecutor tx, int id, DateTime fileTimestampUtc, int year)
    {
        var parameters = Id(id);
        parameters["@Year"] = year;
        DbTime.Add(parameters, "@FileTimestampUtc", fileTimestampUtc);
        tx.ExecuteNonQuery(
            """
            UPDATE StagedItem SET FileTimestampUtcTicks = @FileTimestampUtcTicks, FileTimestampUtcIso = @FileTimestampUtcIso,
                Year = @Year, HasYearConflict = 0
            WHERE Id = @Id
            """,
            parameters);
    }

    public void RepointCollection(IWithinTransactionExecutor tx, int fromCollectionId, int toCollectionId)
    {
        tx.ExecuteNonQuery(
            "UPDATE StagedItem SET CollectionId = @To WHERE CollectionId = @From",
            new Dictionary<string, object?> { ["@From"] = fromCollectionId, ["@To"] = toCollectionId });
    }

    public void SetCopyTempPath(IWithinTransactionExecutor tx, int id, string? copyTempPath)
    {
        var parameters = Id(id);
        parameters["@CopyTempPath"] = copyTempPath;
        tx.ExecuteNonQuery("UPDATE StagedItem SET CopyTempPath = @CopyTempPath WHERE Id = @Id", parameters);
    }

    /// <summary>Records a failed completion attempt and clears the temp path of the copy.</summary>
    public void SetImportError(IWithinTransactionExecutor tx, int id, string error)
    {
        var parameters = Id(id);
        parameters["@ImportError"] = error;
        tx.ExecuteNonQuery("UPDATE StagedItem SET ImportError = @ImportError, CopyTempPath = NULL WHERE Id = @Id", parameters);
    }

    public List<(int Id, string CopyTempPath)> GetWithCopyTempPath(IWithinTransactionExecutor tx)
    {
        return tx.ExecuteQuery(
            "SELECT Id, CopyTempPath FROM StagedItem WHERE CopyTempPath IS NOT NULL",
            r => (r.GetInt("Id"), r.GetString("CopyTempPath")));
    }

    public void ClearAllCopyTempPaths(IWithinTransactionExecutor tx)
    {
        tx.ExecuteNonQuery("UPDATE StagedItem SET CopyTempPath = NULL WHERE CopyTempPath IS NOT NULL");
    }

    /// <summary>Deletes the item together with its source files and warnings (cascade).</summary>
    public void Delete(IWithinTransactionExecutor tx, int id)
    {
        tx.ExecuteNonQuery("DELETE FROM StagedItem WHERE Id = @Id", Id(id));
    }

    public void DeleteByKind(IWithinTransactionExecutor tx, StagedItemKind kind)
    {
        tx.ExecuteNonQuery(
            "DELETE FROM StagedItem WHERE Kind = @Kind",
            new Dictionary<string, object?> { ["@Kind"] = DbEnum.Text(kind) });
    }

    private static int Count(IWithinTransactionExecutor tx, string sql)
    {
        return tx.ExecuteQuery(sql, r => r.GetInt("C"))[0];
    }

    private static Dictionary<string, object?> Id(int id)
    {
        return new Dictionary<string, object?> { ["@Id"] = id };
    }

    public static StagedItem Map(IRowParser row)
    {
        return new StagedItem(
            row.GetInt("Id"),
            row.GetInt("PendingImportId"),
            MediaFileDataSql.Read(row, hasMimeTypeColumn: false),
            DbEnum.Parse<StagedItemKind>(row.GetString("Kind")),
            DbEnum.Parse<StagingDecision>(row.GetString("Decision")),
            row.GetNullableInt("CollectionId"),
            row.GetNullableInt("DetectedYear"),
            row.GetNullableString("DetectedCollectionName"),
            row.GetBool("HasYearConflict"),
            row.GetBool("IsBrowserUnsupported"),
            row.GetNullableString("ImportError"),
            row.GetNullableString("CopyTempPath"));
    }
}
