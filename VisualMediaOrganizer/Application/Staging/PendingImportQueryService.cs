using VisualMediaOrganizer.Application.Guards;
using VisualMediaOrganizer.Application.Importing;
using VisualMediaOrganizer.Domain.Common;
using VisualMediaOrganizer.Domain.Jobs;
using VisualMediaOrganizer.Domain.Staging;
using VisualMediaOrganizer.Infrastructure.Database;
using VisualMediaOrganizer.Infrastructure.Database.Queries.Staging;
using VisualMediaOrganizer.Infrastructure.Database.Repositories;
using VisualMediaOrganizer.Infrastructure.FileSystem;

namespace VisualMediaOrganizer.Application.Staging;

/// <summary>The state of the pending import as the Import page needs it, including why "Complete import" is blocked.</summary>
public sealed record PendingImportState(
    PendingImport Import,
    PendingImportCounts Counts,
    bool CanComplete,
    string? CompleteBlockedReason,
    string? InterruptedNotice,
    JobStatus? LastImportJobStatus);

public sealed record SourceFileState(string Path, bool Available);

/// <summary>A staged item with the availability of each of its source paths.</summary>
public sealed record StagedItemView(StagedItemDetail Detail, IReadOnlyList<SourceFileState> Sources)
{
    public bool IsSourceAvailable => Sources.Any(s => s.Available);
}

/// <summary>Read-side logic of the pending import that goes beyond plain queries.</summary>
public sealed class PendingImportQueryService
{
    private readonly ReadOnlyDatabase _database;
    private readonly PendingImportRepository _pendingImports;
    private readonly ImportJobRepository _jobs;
    private readonly StagedQueryRepository _stagedQueries;
    private readonly GuardService _guard;
    private readonly IFileSystem _fileSystem;

    public PendingImportQueryService(
        ReadOnlyDatabase database,
        PendingImportRepository pendingImports,
        ImportJobRepository jobs,
        StagedQueryRepository stagedQueries,
        GuardService guard,
        IFileSystem fileSystem)
    {
        _database = database;
        _pendingImports = pendingImports;
        _jobs = jobs;
        _stagedQueries = stagedQueries;
        _guard = guard;
        _fileSystem = fileSystem;
    }

    /// <summary>The pending import, or null if none exists.</summary>
    public PendingImportState? GetState()
    {
        var snapshot = _database.Read(tx =>
        {
            var pending = _pendingImports.Get(tx);
            if (pending == null)
            {
                return null;
            }

            var lastImportJob = pending.ImportJobId.HasValue ? _jobs.GetById(tx, pending.ImportJobId.Value) : null;
            return new { Pending = pending, Counts = _stagedQueries.Counts(tx), LastImportJob = lastImportJob };
        });

        if (snapshot == null)
        {
            return null;
        }

        var reason = CompleteBlockedReason(snapshot.Pending, snapshot.Counts);
        var interrupted = snapshot.LastImportJob?.Status == JobStatus.Interrupted && snapshot.Pending.Status == PendingImportStatus.Ready
            ? $"The import was interrupted; {snapshot.Counts.NeedingDecision} items remain."
            : null;

        return new PendingImportState(snapshot.Pending, snapshot.Counts, reason == null, reason, interrupted, snapshot.LastImportJob?.Status);
    }

    /// <summary>True if the most recent scan was interrupted by a stop of the app (its pending import was discarded).</summary>
    public bool LastScanWasInterrupted()
    {
        return _database.Read(tx => _jobs.GetLatest(tx, JobKind.Scan))?.Status == JobStatus.Interrupted;
    }

    public StagedItemView Detail(int stagedItemId)
    {
        var detail = _database.Read(tx => _stagedQueries.Detail(tx, stagedItemId))
            ?? throw new NotFoundException($"The staged item {stagedItemId} does not exist.");
        return new StagedItemView(detail, detail.SourcePaths.Select(path => new SourceFileState(path, _fileSystem.FileExists(path))).ToList());
    }

    private string? CompleteBlockedReason(PendingImport pending, PendingImportCounts counts)
    {
        return pending.Status switch
        {
            PendingImportStatus.Scanning => StagingActionScope.ScanStillRunning,
            PendingImportStatus.Importing => ImportCompletionService.ImportAlreadyRunning,
            _ when counts.NeedingDecision == 0 => ImportCompletionService.NothingToImport,
            _ when counts.Undecided > 0 => ImportCompletionService.UndecidedMessage(counts.Undecided),
            _ => GuardReason(),
        };
    }

    private string? GuardReason()
    {
        try
        {
            _guard.EnsureCanCompleteImport();
            return null;
        }
        catch (GuardConflictException exception)
        {
            return exception.Message;
        }
    }
}
