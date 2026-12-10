using Apollo.Core.Interfaces;
using Microsoft.Data.Sqlite;
using VisualMediaOrganizer.Infrastructure.Database;
using VisualMediaOrganizer.Infrastructure.FileSystem;

namespace VisualMediaOrganizer.Tests.TestSupport;

/// <summary>
/// The test database: a named, shared-cache in-memory SQLite database. A keep-alive connection holds it for the
/// lifetime of the test store, because an in-memory database disappears with its last connection. Backups go
/// into further in-memory databases; a placeholder file marks each backup path in the in-memory file system.
/// </summary>
public sealed class InMemoryMediaStoreDatabase : IMediaStoreDatabase, IDisposable
{
    private readonly object _lock = new();
    private readonly IFileSystem _fileSystem;
    private readonly string _name = $"vmo-{Guid.NewGuid():N}";
    private readonly List<SqliteConnection> _keepAlive = [];
    private readonly Dictionary<string, string> _backups = new(StringComparer.OrdinalIgnoreCase);

    public InMemoryMediaStoreDatabase(IFileSystem fileSystem)
    {
        _fileSystem = fileSystem;
        ConnectionString = CreateConnectionString(_name, foreignKeys: true);
        KeepAlive(ConnectionString);
    }

    public string ConnectionString { get; }

    public IDatabaseConnectionConfiguration CreateBackupTarget(string backupPath)
    {
        lock (_lock)
        {
            var connectionString = CreateConnectionString($"{_name}-backup-{_backups.Count + 1}", foreignKeys: false);
            KeepAlive(connectionString);
            _backups[_fileSystem.GetFullPath(backupPath)] = connectionString;
            using (_fileSystem.CreateNew(backupPath))
            {
            }

            return new SqliteConnectionConfiguration(connectionString);
        }
    }

    /// <summary>The connection string of the backup made at <paramref name="backupPath"/>.</summary>
    public string BackupConnectionString(string backupPath)
    {
        lock (_lock)
        {
            return _backups[_fileSystem.GetFullPath(backupPath)];
        }
    }

    public void Dispose()
    {
        lock (_lock)
        {
            foreach (var connection in _keepAlive)
            {
                connection.Dispose();
            }

            _keepAlive.Clear();
        }
    }

    private void KeepAlive(string connectionString)
    {
        var connection = new SqliteConnection(connectionString);
        connection.Open();
        _keepAlive.Add(connection);
    }

    private static string CreateConnectionString(string name, bool foreignKeys)
    {
        return new SqliteConnectionStringBuilder
        {
            DataSource = name,
            Mode = SqliteOpenMode.Memory,
            Cache = SqliteCacheMode.Shared,
            ForeignKeys = foreignKeys,
            DefaultTimeout = 30,
        }.ToString();
    }
}
