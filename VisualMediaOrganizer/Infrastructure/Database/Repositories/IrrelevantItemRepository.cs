using Apollo.Core.Interfaces;
using VisualMediaOrganizer.Domain.Media;
using VisualMediaOrganizer.Domain.Paths;

namespace VisualMediaOrganizer.Infrastructure.Database.Repositories;

/// <summary>Write-side access to the IrrelevantItem table.</summary>
public sealed class IrrelevantItemRepository
{
    public int Insert(
        IWithinTransactionExecutor tx,
        MediaFileData file,
        string? storedPath,
        int? importJobId,
        DateTime markedAtUtc)
    {
        var parameters = InsertParameters(file, storedPath, importJobId, markedAtUtc);
        return tx.ExecuteQuery($"{InsertStatement} RETURNING Id", r => r.GetInt("Id"), parameters)[0];
    }

    /// <summary>Inserts the item unless its hash is already remembered. Returns true if a row was inserted.</summary>
    public bool InsertIfMissing(
        IWithinTransactionExecutor tx,
        MediaFileData file,
        int? importJobId,
        DateTime markedAtUtc)
    {
        var parameters = InsertParameters(file, null, importJobId, markedAtUtc);
        return tx.ExecuteNonQuery($"{InsertStatement} ON CONFLICT (Sha256) DO NOTHING", parameters) > 0;
    }

    public IrrelevantItem? GetById(IWithinTransactionExecutor tx, int id)
    {
        return tx.ExecuteQuery("SELECT * FROM IrrelevantItem WHERE Id = @Id", Map, new Dictionary<string, object?> { ["@Id"] = id })
            .FirstOrDefault();
    }

    public IrrelevantItem? GetBySha(IWithinTransactionExecutor tx, string sha256)
    {
        return tx.ExecuteQuery(
            "SELECT * FROM IrrelevantItem WHERE Sha256 = @Sha256",
            Map,
            new Dictionary<string, object?> { ["@Sha256"] = sha256 }).FirstOrDefault();
    }

    public bool StoredPathKeyExists(IWithinTransactionExecutor tx, string storedPathKey)
    {
        return tx.ExecuteQuery(
            "SELECT 1 AS X FROM IrrelevantItem WHERE StoredPathKey = @Key LIMIT 1",
            r => r.GetInt("X"),
            new Dictionary<string, object?> { ["@Key"] = storedPathKey }).Count > 0;
    }

    /// <summary>True if any trashed item is stored inside the folder.</summary>
    public bool AnyUnderFolder(IWithinTransactionExecutor tx, string folder)
    {
        return tx.ExecuteQuery(
            "SELECT 1 AS X FROM IrrelevantItem WHERE StoredPathKey IS NOT NULL AND substr(StoredPathKey, 1, length(@PrefixKey)) = @PrefixKey LIMIT 1",
            r => r.GetInt("X"),
            new Dictionary<string, object?> { ["@PrefixKey"] = StoredPaths.FolderPrefixKey(folder) }).Count > 0;
    }

    public void Delete(IWithinTransactionExecutor tx, int id)
    {
        tx.ExecuteNonQuery("DELETE FROM IrrelevantItem WHERE Id = @Id", new Dictionary<string, object?> { ["@Id"] = id });
    }

    /// <summary>Rewrites the stored paths of all trashed files inside a folder (collection rename).</summary>
    public int RewriteFolderPrefix(IWithinTransactionExecutor tx, string oldFolder, string newFolder)
    {
        return tx.ExecuteNonQuery(
            """
            UPDATE IrrelevantItem SET
                StoredPath = @NewPrefix || substr(StoredPath, length(@OldPrefix) + 1),
                StoredPathKey = @NewPrefixKey || substr(StoredPathKey, length(@OldPrefixKey) + 1)
            WHERE StoredPathKey IS NOT NULL AND substr(StoredPathKey, 1, length(@OldPrefixKey)) = @OldPrefixKey
            """,
            MediaItemRepository.FolderPrefixParameters(oldFolder, newFolder));
    }

    /// <summary>The next batch of trashed items (with a file in trash/) after an id, in id order (empty trash).</summary>
    public List<(int Id, string StoredPath)> GetTrashedBatch(IWithinTransactionExecutor tx, int afterId, int limit)
    {
        return tx.ExecuteQuery(
            "SELECT Id, StoredPath FROM IrrelevantItem WHERE StoredPath IS NOT NULL AND Id > @AfterId ORDER BY Id LIMIT @Limit",
            r => (r.GetInt("Id"), r.GetString("StoredPath")),
            new Dictionary<string, object?> { ["@AfterId"] = afterId, ["@Limit"] = limit });
    }

    /// <summary>Forgets the trash location of an item whose file was deleted; it stays remembered as irrelevant.</summary>
    public void ClearTrashPath(IWithinTransactionExecutor tx, int id)
    {
        tx.ExecuteNonQuery(
            "UPDATE IrrelevantItem SET StoredPath = NULL, StoredPathKey = NULL WHERE Id = @Id",
            new Dictionary<string, object?> { ["@Id"] = id });
    }

    public int Count(IWithinTransactionExecutor tx)
    {
        return tx.ExecuteQuery("SELECT COUNT(*) AS C FROM IrrelevantItem", r => r.GetInt("C"))[0];
    }

    private const string InsertStatement =
        $"""
        INSERT INTO IrrelevantItem ({MediaFileDataSql.Columns}, MimeType, StoredPath, StoredPathKey, ImportJobId,
            MarkedIrrelevantAtUtcTicks, MarkedIrrelevantAtUtcIso)
        VALUES ({MediaFileDataSql.Values}, @MimeType, @StoredPath, @StoredPathKey, @ImportJobId,
            @MarkedIrrelevantAtUtcTicks, @MarkedIrrelevantAtUtcIso)
        """;

    private static Dictionary<string, object?> InsertParameters(
        MediaFileData file,
        string? storedPath,
        int? importJobId,
        DateTime markedAtUtc)
    {
        var parameters = MediaFileDataSql.Parameters(file);
        parameters["@StoredPath"] = storedPath;
        parameters["@StoredPathKey"] = storedPath == null ? null : StoredPaths.Key(storedPath);
        parameters["@ImportJobId"] = importJobId;
        DbTime.Add(parameters, "@MarkedIrrelevantAtUtc", markedAtUtc);
        return parameters;
    }

    public static IrrelevantItem Map(IRowParser row)
    {
        return new IrrelevantItem(
            row.GetInt("Id"),
            MediaFileDataSql.Read(row),
            row.GetNullableString("StoredPath"),
            row.GetNullableInt("ImportJobId"),
            DbTime.Read(row, "MarkedIrrelevantAtUtc"));
    }
}
