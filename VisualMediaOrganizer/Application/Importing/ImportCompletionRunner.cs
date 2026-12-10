using Microsoft.Extensions.Logging;
using VisualMediaOrganizer.Domain.Jobs;
using VisualMediaOrganizer.Domain.Staging;
using VisualMediaOrganizer.Infrastructure.Database;
using VisualMediaOrganizer.Infrastructure.Database.Repositories;
using VisualMediaOrganizer.Infrastructure.FileSystem;
using VisualMediaOrganizer.Infrastructure.Jobs;

namespace VisualMediaOrganizer.Application.Importing;

/// <summary>
/// Runs an import completion in the background (steps 5.5.2–5.5.5, after the decisions were validated).
/// Cancelling stops after the current file; failed items stay staged with their error. If the app stops meanwhile,
/// the import stays in 'Importing' and the startup recovery takes over.
/// </summary>
public sealed class ImportCompletionRunner
{
    private readonly IrrelevantDecisionStep _irrelevantStep;
    private readonly CollectionDecisionStep _collectionStep;
    private readonly IDatabaseAccessorFactory _accessorFactory;
    private readonly StagedItemRepository _stagedItems;
    private readonly PendingImportRepository _pendingImports;
    private readonly ImportJobRepository _jobs;
    private readonly StagingThumbnailFolder _stagingThumbnails;
    private readonly JobCoordinator _coordinator;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<ImportCompletionRunner> _logger;

    public ImportCompletionRunner(
        IrrelevantDecisionStep irrelevantStep,
        CollectionDecisionStep collectionStep,
        IDatabaseAccessorFactory accessorFactory,
        StagedItemRepository stagedItems,
        PendingImportRepository pendingImports,
        ImportJobRepository jobs,
        StagingThumbnailFolder stagingThumbnails,
        JobCoordinator coordinator,
        TimeProvider timeProvider,
        ILogger<ImportCompletionRunner> logger)
    {
        _irrelevantStep = irrelevantStep;
        _collectionStep = collectionStep;
        _accessorFactory = accessorFactory;
        _stagedItems = stagedItems;
        _pendingImports = pendingImports;
        _jobs = jobs;
        _stagingThumbnails = stagingThumbnails;
        _coordinator = coordinator;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task RunAsync(RunningJob job)
    {
        var counters = new JobCounters();
        var errors = new List<JobErrorEntry>();
        var status = JobStatus.Failed;
        var userCancellation = job.CancellationToken;

        try
        {
            _logger.LogInformation("Import {JobId} started", job.JobId);
            job.Progress.SetPhase("Marking irrelevant items", 0);
            counters.MarkedIrrelevant = _irrelevantStep.Run(job.JobId);

            var itemIds = ReadCollectionDecisionIds();
            job.Progress.SetPhase("Copying", itemIds.Count);
            foreach (var itemId in itemIds)
            {
                userCancellation.ThrowIfCancellationRequested();

                var outcome = await ImportItemAsync(itemId, job.JobId);
                if (outcome == null)
                {
                    continue;
                }

                if (outcome.Succeeded)
                {
                    counters.Imported++;
                }
                else
                {
                    counters.Errors++;
                    errors.Add(new JobErrorEntry(outcome.SourcePath, outcome.Error!, outcome.StagedItemId));
                }

                job.Progress.Advance(outcome.FileName);
            }

            status = counters.Errors > 0 ? JobStatus.CompletedWithErrors : JobStatus.Completed;
            FinishPendingImport(job.JobId, status, counters, errors);
            _logger.LogInformation(
                "Import {JobId} finished: {Imported} imported, {Irrelevant} marked irrelevant, {Errors} failed",
                job.JobId, counters.Imported, counters.MarkedIrrelevant, counters.Errors);
        }
        catch (OperationCanceledException) when (userCancellation.IsCancellationRequested)
        {
            status = JobStatus.Cancelled;
            _logger.LogInformation("Import {JobId} was cancelled", job.JobId);
            ReturnToReview(job.JobId, status, counters, errors);
        }
        catch (Exception exception)
        {
            status = JobStatus.Failed;
            _logger.LogError(exception, "Import {JobId} failed", job.JobId);
            errors.Add(new JobErrorEntry(null, exception.Message));
            ReturnToReview(job.JobId, status, counters, errors);
        }
        finally
        {
            _coordinator.Finish(job, status);
        }
    }

    private async Task<ImportItemOutcome?> ImportItemAsync(int stagedItemId, int jobId)
    {
        try
        {
            return await _collectionStep.RunAsync(stagedItemId, jobId);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _logger.LogError(exception, "Importing staged item {StagedItemId} failed", stagedItemId);
            try
            {
                using var accessor = _accessorFactory.Create();
                accessor.ExecuteInTransaction(tx => _stagedItems.SetImportError(tx, stagedItemId, exception.Message));
            }
            catch (Exception inner)
            {
                _logger.LogError(inner, "Could not record the import error of staged item {StagedItemId}", stagedItemId);
            }

            return new ImportItemOutcome(stagedItemId, $"#{stagedItemId}", false, exception.Message, null);
        }
    }

    private List<int> ReadCollectionDecisionIds()
    {
        using var accessor = _accessorFactory.Create();
        return accessor.ExecuteInReadTransaction(tx => _stagedItems.GetIdsByDecision(tx, StagingDecision.Collection));
    }

    /// <summary>All succeeded: clear the pending import. Otherwise keep only the failed items for retry or cancel.</summary>
    private void FinishPendingImport(int jobId, JobStatus status, JobCounters counters, List<JobErrorEntry> errors)
    {
        using var accessor = _accessorFactory.Create();
        var cleared = accessor.ExecuteInTransaction(tx =>
        {
            var remaining = _stagedItems.CountNeedingDecision(tx);
            if (remaining == 0)
            {
                _pendingImports.Delete(tx);
            }
            else
            {
                _stagedItems.DeleteByKind(tx, StagedItemKind.AlreadyInLibrary);
                _pendingImports.SetStatus(tx, PendingImportStatus.Ready);
            }

            _jobs.Finish(tx, jobId, status, counters, errors, Now());
            return remaining == 0;
        });

        if (cleared)
        {
            _stagingThumbnails.Clear();
        }
    }

    /// <summary>Cancelled or failed: the remaining items stay staged and the review continues.</summary>
    private void ReturnToReview(int jobId, JobStatus status, JobCounters counters, List<JobErrorEntry> errors)
    {
        try
        {
            using var accessor = _accessorFactory.Create();
            accessor.ExecuteInTransaction(tx =>
            {
                _pendingImports.SetStatus(tx, PendingImportStatus.Ready);
                _jobs.Finish(tx, jobId, status, counters, errors, Now());
            });
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Could not finish import job {JobId}", jobId);
        }
    }

    private DateTime Now()
    {
        return _timeProvider.GetUtcNow().UtcDateTime;
    }
}
