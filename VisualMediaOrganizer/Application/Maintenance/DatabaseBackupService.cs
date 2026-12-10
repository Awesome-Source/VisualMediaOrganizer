using Microsoft.Extensions.Logging;
using VisualMediaOrganizer.Infrastructure.Database;
using VisualMediaOrganizer.Infrastructure.FileSystem;

namespace VisualMediaOrganizer.Application.Maintenance;

public sealed record BackupResult(string RelativePath, long SizeBytes);

/// <summary>Backs up the database into db_backups/VisualMediaOrganizer_&lt;yyyyMMdd_HHmmss&gt;.db (local time). Never blocked.</summary>
public sealed class DatabaseBackupService
{
    /// <summary>The size of the database; a backup copies every page, so this is also the size of the backup.</summary>
    private const string DatabaseSizeQuery = "SELECT page_count * page_size AS V FROM pragma_page_count(), pragma_page_size()";

    private readonly IDatabaseAccessorFactory _accessorFactory;
    private readonly IMediaStoreDatabase _database;
    private readonly MediaStorePaths _paths;
    private readonly IFileSystem _fileSystem;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<DatabaseBackupService> _logger;

    public DatabaseBackupService(
        IDatabaseAccessorFactory accessorFactory,
        IMediaStoreDatabase database,
        MediaStorePaths paths,
        IFileSystem fileSystem,
        TimeProvider timeProvider,
        ILogger<DatabaseBackupService> logger)
    {
        _accessorFactory = accessorFactory;
        _database = database;
        _paths = paths;
        _fileSystem = fileSystem;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public BackupResult Backup()
    {
        var localNow = TimeZoneInfo.ConvertTime(_timeProvider.GetUtcNow(), _timeProvider.LocalTimeZone);
        var baseName = $"VisualMediaOrganizer_{localNow:yyyyMMdd_HHmmss}";
        _fileSystem.CreateDirectory(_paths.DbBackups);

        var target = Path.Combine(_paths.DbBackups, baseName + ".db");
        for (var number = 2; _fileSystem.FileExists(target); number++)
        {
            target = Path.Combine(_paths.DbBackups, $"{baseName}_{number}.db");
        }

        long sizeBytes;
        using (var accessor = _accessorFactory.Create())
        {
            accessor.BackupTo(_database.CreateBackupTarget(target));
            sizeBytes = accessor.ExecuteQuery(DatabaseSizeQuery, row => row.GetLong("V"))[0];
        }

        _logger.LogInformation("Database backed up to {Target}", target);
        return new BackupResult(_paths.ToRelative(target), sizeBytes);
    }
}
