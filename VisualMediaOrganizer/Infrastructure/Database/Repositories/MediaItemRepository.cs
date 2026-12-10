using Apollo.Core.Interfaces;
using VisualMediaOrganizer.Domain.Media;
using VisualMediaOrganizer.Domain.Paths;

namespace VisualMediaOrganizer.Infrastructure.Database.Repositories;

/// <summary>Write-side access to the MediaItem table (the library).</summary>
public sealed class MediaItemRepository
{
    private const string Select = "SELECT m.* FROM MediaItem m";

    public int Insert(
        IWithinTransactionExecutor tx,
        MediaFileData file,
        int collectionId,
        string storedPath,
        int? importJobId,
        DateTime nowUtc)
    {
        var parameters = MediaFileDataSql.Parameters(file);
        parameters["@CollectionId"] = collectionId;
        parameters["@StoredPath"] = storedPath;
        parameters["@StoredPathKey"] = StoredPaths.Key(storedPath);
        parameters["@ImportJobId"] = importJobId;
        DbTime.Add(parameters, "@ImportedAtUtc", nowUtc);
        DbTime.Add(parameters, "@UpdatedAtUtc", nowUtc);

        return tx.ExecuteQuery(
            $"""
            INSERT INTO MediaItem ({MediaFileDataSql.Columns}, FileNameKey, MimeType, CollectionId, StoredPath, StoredPathKey,
                ImportJobId, ImportedAtUtcTicks, ImportedAtUtcIso, UpdatedAtUtcTicks, UpdatedAtUtcIso)
            VALUES ({MediaFileDataSql.Values}, @FileNameKey, @MimeType, @CollectionId, @StoredPath, @StoredPathKey,
                @ImportJobId, @ImportedAtUtcTicks, @ImportedAtUtcIso, @UpdatedAtUtcTicks, @UpdatedAtUtcIso)
            RETURNING Id
            """,
            r => r.GetInt("Id"),
            parameters)[0];
    }

    public MediaItem? GetById(IWithinTransactionExecutor tx, int id)
    {
        return tx.ExecuteQuery($"{Select} WHERE m.Id = @Id", Map, Id(id)).FirstOrDefault();
    }

    public List<MediaItem> GetBySelection(IWithinTransactionExecutor tx, int selectionId)
    {
        return tx.ExecuteQuery(
            $"{Select} JOIN SelectionItem s ON s.ItemId = m.Id WHERE s.SelectionId = @SelectionId ORDER BY m.Id",
            Map,
            SelectionWriter.Parameters(selectionId));
    }

    public List<MediaItem> GetByCollection(IWithinTransactionExecutor tx, int collectionId)
    {
        return tx.ExecuteQuery(
            $"{Select} WHERE m.CollectionId = @CollectionId ORDER BY m.Id",
            Map,
            new Dictionary<string, object?> { ["@CollectionId"] = collectionId });
    }

    public int CountByCollection(IWithinTransactionExecutor tx, int collectionId)
    {
        return tx.ExecuteQuery(
            "SELECT COUNT(*) AS C FROM MediaItem WHERE CollectionId = @CollectionId",
            r => r.GetInt("C"),
            new Dictionary<string, object?> { ["@CollectionId"] = collectionId })[0];
    }

    public bool StoredPathKeyExists(IWithinTransactionExecutor tx, string storedPathKey, int? excludeId = null)
    {
        return tx.ExecuteQuery(
            "SELECT 1 AS X FROM MediaItem WHERE StoredPathKey = @Key AND (@ExcludeId IS NULL OR Id <> @ExcludeId) LIMIT 1",
            r => r.GetInt("X"),
            new Dictionary<string, object?> { ["@Key"] = storedPathKey, ["@ExcludeId"] = excludeId }).Count > 0;
    }

    /// <summary>True if any library item is stored inside the folder.</summary>
    public bool AnyUnderFolder(IWithinTransactionExecutor tx, string folder)
    {
        return tx.ExecuteQuery(
            "SELECT 1 AS X FROM MediaItem WHERE substr(StoredPathKey, 1, length(@PrefixKey)) = @PrefixKey LIMIT 1",
            r => r.GetInt("X"),
            new Dictionary<string, object?> { ["@PrefixKey"] = StoredPaths.FolderPrefixKey(folder) }).Count > 0;
    }

    public int Count(IWithinTransactionExecutor tx)
    {
        return tx.ExecuteQuery("SELECT COUNT(*) AS C FROM MediaItem", r => r.GetInt("C"))[0];
    }

    /// <summary>The next batch of stored files after an id, in id order (store verification).</summary>
    public List<(int Id, string StoredPath, string Sha256)> GetStoredFileBatch(IWithinTransactionExecutor tx, int afterId, int limit)
    {
        return tx.ExecuteQuery(
            "SELECT Id, StoredPath, Sha256 FROM MediaItem WHERE Id > @AfterId ORDER BY Id LIMIT @Limit",
            r => (r.GetInt("Id"), r.GetString("StoredPath"), r.GetString("Sha256")),
            new Dictionary<string, object?> { ["@AfterId"] = afterId, ["@Limit"] = limit });
    }

    /// <summary>Which of the given stored path keys belong to library items (at most 500 keys per call).</summary>
    public HashSet<string> FindExistingStoredPathKeys(IWithinTransactionExecutor tx, IReadOnlyList<string> keys)
    {
        if (keys.Count == 0)
        {
            return [];
        }

        var parameters = new Dictionary<string, object?>();
        for (var i = 0; i < keys.Count; i++)
        {
            parameters[$"@k{i}"] = keys[i];
        }

        var rows = tx.ExecuteQuery(
            $"SELECT StoredPathKey FROM MediaItem WHERE StoredPathKey IN ({string.Join(", ", parameters.Keys)})",
            r => r.GetString("StoredPathKey"),
            parameters);
        return rows.ToHashSet(StringComparer.Ordinal);
    }

    public bool ShaExists(IWithinTransactionExecutor tx, string sha256)
    {
        return tx.ExecuteQuery(
            "SELECT 1 AS X FROM MediaItem WHERE Sha256 = @Sha256 LIMIT 1",
            r => r.GetInt("X"),
            new Dictionary<string, object?> { ["@Sha256"] = sha256 }).Count > 0;
    }

    /// <summary>Changes year, collection and stored path together (rules 4.2, 4.8).</summary>
    public void UpdatePlacement(
        IWithinTransactionExecutor tx,
        int id,
        int year,
        int collectionId,
        string storedPath,
        DateTime nowUtc)
    {
        var parameters = Id(id);
        parameters["@Year"] = year;
        parameters["@CollectionId"] = collectionId;
        parameters["@StoredPath"] = storedPath;
        parameters["@StoredPathKey"] = StoredPaths.Key(storedPath);
        DbTime.Add(parameters, "@UpdatedAtUtc", nowUtc);
        tx.ExecuteNonQuery(
            """
            UPDATE MediaItem SET Year = @Year, CollectionId = @CollectionId, StoredPath = @StoredPath, StoredPathKey = @StoredPathKey,
                UpdatedAtUtcTicks = @UpdatedAtUtcTicks, UpdatedAtUtcIso = @UpdatedAtUtcIso
            WHERE Id = @Id
            """,
            parameters);
    }

    public void UpdateFileTimestamp(IWithinTransactionExecutor tx, int id, DateTime fileTimestampUtc, DateTime nowUtc)
    {
        var parameters = Id(id);
        DbTime.Add(parameters, "@FileTimestampUtc", fileTimestampUtc);
        DbTime.Add(parameters, "@UpdatedAtUtc", nowUtc);
        tx.ExecuteNonQuery(
            """
            UPDATE MediaItem SET FileTimestampUtcTicks = @FileTimestampUtcTicks, FileTimestampUtcIso = @FileTimestampUtcIso,
                UpdatedAtUtcTicks = @UpdatedAtUtcTicks, UpdatedAtUtcIso = @UpdatedAtUtcIso
            WHERE Id = @Id
            """,
            parameters);
    }

    /// <summary>Rewrites the stored paths of all files inside a folder (collection rename).</summary>
    public int RewriteFolderPrefix(IWithinTransactionExecutor tx, string oldFolder, string newFolder, DateTime nowUtc)
    {
        var parameters = FolderPrefixParameters(oldFolder, newFolder);
        DbTime.Add(parameters, "@UpdatedAtUtc", nowUtc);
        return tx.ExecuteNonQuery(
            """
            UPDATE MediaItem SET
                StoredPath = @NewPrefix || substr(StoredPath, length(@OldPrefix) + 1),
                StoredPathKey = @NewPrefixKey || substr(StoredPathKey, length(@OldPrefixKey) + 1),
                UpdatedAtUtcTicks = @UpdatedAtUtcTicks, UpdatedAtUtcIso = @UpdatedAtUtcIso
            WHERE substr(StoredPathKey, 1, length(@OldPrefixKey)) = @OldPrefixKey
            """,
            parameters);
    }

    public void Delete(IWithinTransactionExecutor tx, int id)
    {
        tx.ExecuteNonQuery("DELETE FROM MediaItem WHERE Id = @Id", Id(id));
    }

    internal static Dictionary<string, object?> FolderPrefixParameters(string oldFolder, string newFolder)
    {
        var oldPrefix = Path.TrimEndingDirectorySeparator(oldFolder) + Path.DirectorySeparatorChar;
        var newPrefix = Path.TrimEndingDirectorySeparator(newFolder) + Path.DirectorySeparatorChar;
        return new Dictionary<string, object?>
        {
            ["@OldPrefix"] = oldPrefix,
            ["@NewPrefix"] = newPrefix,
            ["@OldPrefixKey"] = StoredPaths.Key(oldPrefix),
            ["@NewPrefixKey"] = StoredPaths.Key(newPrefix),
        };
    }

    private static Dictionary<string, object?> Id(int id)
    {
        return new Dictionary<string, object?> { ["@Id"] = id };
    }

    public static MediaItem Map(IRowParser row)
    {
        return new MediaItem(
            row.GetInt("Id"),
            MediaFileDataSql.Read(row),
            row.GetInt("CollectionId"),
            row.GetInt("LabelCount"),
            row.GetInt("LocationCount"),
            row.GetInt("PersonCount"),
            row.GetBool("NoLabel"),
            row.GetBool("NoLocation"),
            row.GetBool("NoPerson"),
            row.GetString("StoredPath"),
            row.GetNullableInt("ImportJobId"),
            DbTime.Read(row, "ImportedAtUtc"),
            DbTime.Read(row, "UpdatedAtUtc"));
    }
}
