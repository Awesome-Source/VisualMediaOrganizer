using VisualMediaOrganizer.Application.Guards;
using VisualMediaOrganizer.Application.Jobs;
using VisualMediaOrganizer.Application.Staging;
using VisualMediaOrganizer.Domain.Common;
using VisualMediaOrganizer.Domain.Jobs;
using VisualMediaOrganizer.Domain.Staging;
using VisualMediaOrganizer.Infrastructure.Database;
using VisualMediaOrganizer.Infrastructure.Database.Repositories;
using VisualMediaOrganizer.Infrastructure.Jobs;

namespace VisualMediaOrganizer.Application.Importing;

/// <summary>
/// Starts the completion of the pending import (spec 5.5): checks guards and decisions (409 otherwise), rejects
/// collection decisions that are no longer valid (listing the affected items) and runs the rest in the background.
/// </summary>
public sealed class ImportCompletionService
{
    public const string NothingToImport = "There is nothing to decide in the pending import. Cancel the import instead.";
    public const string ImportAlreadyRunning = "The import is already being completed.";
    public const string InvalidCollectionDecisions = "Some items are assigned to a collection that no longer exists or belongs to another year. Assign them again.";

    private readonly GuardService _guard;
    private readonly JobCoordinator _coordinator;
    private readonly IDatabaseAccessorFactory _accessorFactory;
    private readonly PendingImportRepository _pendingImports;
    private readonly StagedItemRepository _stagedItems;
    private readonly ImportJobRepository _jobs;
    private readonly ImportCompletionRunner _runner;
    private readonly TimeProvider _timeProvider;

    public ImportCompletionService(
        GuardService guard,
        JobCoordinator coordinator,
        IDatabaseAccessorFactory accessorFactory,
        PendingImportRepository pendingImports,
        StagedItemRepository stagedItems,
        ImportJobRepository jobs,
        ImportCompletionRunner runner,
        TimeProvider timeProvider)
    {
        _guard = guard;
        _coordinator = coordinator;
        _accessorFactory = accessorFactory;
        _pendingImports = pendingImports;
        _stagedItems = stagedItems;
        _jobs = jobs;
        _runner = runner;
        _timeProvider = timeProvider;
    }

    public static string UndecidedMessage(int undecidedCount)
    {
        return $"{undecidedCount} item(s) are still undecided. Decide every item before completing the import.";
    }

    public JobStart Start()
    {
        var job = _coordinator.Start(JobKind.Import, EnsureCanComplete, CreateJob);
        var completion = Task.Run(() => _runner.RunAsync(job));
        return new JobStart(job.JobId, completion);
    }

    private void EnsureCanComplete()
    {
        _guard.EnsureCanCompleteImport();

        using var accessor = _accessorFactory.Create();
        accessor.ExecuteInReadTransaction(tx =>
        {
            var pending = _pendingImports.Get(tx) ?? throw new NotFoundException(StagingActionScope.NoPendingImport);
            if (pending.Status != PendingImportStatus.Ready)
            {
                throw new GuardConflictException(pending.Status == PendingImportStatus.Scanning ? StagingActionScope.ScanStillRunning : ImportAlreadyRunning);
            }

            if (_stagedItems.CountNeedingDecision(tx) == 0)
            {
                throw new GuardConflictException(NothingToImport);
            }

            var undecided = _stagedItems.CountUndecided(tx);
            if (undecided > 0)
            {
                throw new GuardConflictException(UndecidedMessage(undecided));
            }

            var invalid = _stagedItems.GetIdsWithInvalidCollectionDecision(tx);
            if (invalid.Count > 0)
            {
                throw new DomainValidationException(InvalidCollectionDecisions, invalid);
            }

            return 0;
        });
    }

    private int CreateJob()
    {
        using var accessor = _accessorFactory.Create();
        return accessor.ExecuteInTransaction(tx =>
        {
            var pending = _pendingImports.Get(tx)!;
            var jobId = _jobs.Insert(tx, JobKind.Import, pending.RootPath, _timeProvider.GetUtcNow().UtcDateTime);
            _pendingImports.SetImporting(tx, jobId);
            return jobId;
        });
    }
}
