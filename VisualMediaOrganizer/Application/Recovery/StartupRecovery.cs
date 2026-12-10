using Microsoft.Extensions.Logging;
using VisualMediaOrganizer.Application.Staging;
using VisualMediaOrganizer.Domain.Staging;
using VisualMediaOrganizer.Infrastructure.Database;
using VisualMediaOrganizer.Infrastructure.Database.Repositories;
using VisualMediaOrganizer.Infrastructure.FileSystem;

namespace VisualMediaOrganizer.Application.Recovery;

/// <summary>
/// Runs after the DB patches and before requests are served (spec 6.4). File moves of a library action the app
/// stopped in the middle of are repaired first, from the move journal.
/// </summary>
public sealed class StartupRecovery
{
    private readonly IDatabaseAccessorFactory _accessorFactory;
    private readonly ImportJobRepository _jobs;
    private readonly PendingImportRepository _pendingImports;
    private readonly StagedItemRepository _stagedItems;
    private readonly PendingImportDiscarder _discarder;
    private readonly StoreMoveRecovery _storeMoveRecovery;
    private readonly StagingThumbnailFolder _stagingThumbnails;
    private readonly IFileSystem _fileSystem;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<StartupRecovery> _logger;

    public StartupRecovery(
        IDatabaseAccessorFactory accessorFactory,
        ImportJobRepository jobs,
        PendingImportRepository pendingImports,
        StagedItemRepository stagedItems,
        PendingImportDiscarder discarder,
        StoreMoveRecovery storeMoveRecovery,
        StagingThumbnailFolder stagingThumbnails,
        IFileSystem fileSystem,
        TimeProvider timeProvider,
        ILogger<StartupRecovery> logger)
    {
        _accessorFactory = accessorFactory;
        _jobs = jobs;
        _pendingImports = pendingImports;
        _stagedItems = stagedItems;
        _discarder = discarder;
        _storeMoveRecovery = storeMoveRecovery;
        _stagingThumbnails = stagingThumbnails;
        _fileSystem = fileSystem;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public void Run()
    {
        using var accessor = _accessorFactory.Create();

        // 0. Moves of an interrupted library action that the DB never committed are moved back.
        _storeMoveRecovery.Run(accessor);

        // 1. Jobs still marked as running were interrupted by the stop.
        var interrupted = accessor.ExecuteInTransaction(tx => _jobs.MarkRunningAsInterrupted(tx, _timeProvider.GetUtcNow().UtcDateTime));
        if (interrupted > 0)
        {
            _logger.LogWarning("{Count} job(s) were interrupted by the last stop", interrupted);
        }

        var pending = accessor.ExecuteInReadTransaction(_pendingImports.Get);

        // 2. A scan cannot be resumed: discard its pending import.
        if (pending?.Status == PendingImportStatus.Scanning)
        {
            _logger.LogWarning("Discarding the pending import of an interrupted scan");
            _discarder.Discard(accessor);
            pending = null;
        }

        // 3. An interrupted import stays pending: remove temp files of copies in progress and return to review.
        if (pending?.Status == PendingImportStatus.Importing)
        {
            foreach (var (_, copyTempPath) in accessor.ExecuteInReadTransaction(_stagedItems.GetWithCopyTempPath))
            {
                _fileSystem.TryDeleteFile(copyTempPath);
            }

            var remaining = accessor.ExecuteInTransaction(tx =>
            {
                _stagedItems.ClearAllCopyTempPaths(tx);
                _pendingImports.SetStatus(tx, PendingImportStatus.Ready);
                return _stagedItems.CountNeedingDecision(tx);
            });
            _logger.LogWarning("The import was interrupted; {Remaining} item(s) remain", remaining);
        }

        // 5. Leftover selections, and staging thumbnails without a pending import.
        accessor.ExecuteInTransaction(SelectionWriter.DeleteAll);
        if (pending == null)
        {
            _stagingThumbnails.Clear();
        }
    }
}
