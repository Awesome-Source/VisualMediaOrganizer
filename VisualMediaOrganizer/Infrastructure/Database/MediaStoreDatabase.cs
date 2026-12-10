using Apollo.Core.Interfaces;
using Microsoft.Data.Sqlite;
using VisualMediaOrganizer.Infrastructure.FileSystem;

namespace VisualMediaOrganizer.Infrastructure.Database;

/// <summary>The database file in the media store, derived from the media store path (never from configuration or the DB).</summary>
public sealed class MediaStoreDatabase : IMediaStoreDatabase
{
    public MediaStoreDatabase(MediaStorePaths paths)
    {
        FilePath = paths.DatabaseFile;
        var builder = new SqliteConnectionStringBuilder
        {
            DataSource = FilePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            ForeignKeys = true,
            DefaultTimeout = 30,
        };
        ConnectionString = builder.ToString();
    }

    public string FilePath { get; }

    public string ConnectionString { get; }

    /// <summary>SQLite creates the backup file itself.</summary>
    public IDatabaseConnectionConfiguration CreateBackupTarget(string backupPath)
    {
        var builder = new SqliteConnectionStringBuilder { DataSource = backupPath, Pooling = false };
        return new SqliteConnectionConfiguration(builder.ToString());
    }
}
