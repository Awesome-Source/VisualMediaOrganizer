using Microsoft.Extensions.Logging;
using VisualMediaOrganizer.Application.Staging;
using VisualMediaOrganizer.Domain.Jobs;
using VisualMediaOrganizer.Domain.Staging;
using VisualMediaOrganizer.Infrastructure.Database;
using VisualMediaOrganizer.Infrastructure.Database.Repositories;
using VisualMediaOrganizer.Infrastructure.FileSystem;
using VisualMediaOrganizer.Infrastructure.Jobs;

namespace VisualMediaOrganizer.Application.Scanning;

/// <summary>
/// Runs a scan job: walk, hash, aggregate, classify, write the staging rows, and finish the job.
/// A cancelled or failed scan discards the pending import.
/// </summary>
public sealed class ScanJobRunner
{
    private readonly DirectoryWalker _walker;
    private readonly SourceFileScanner _scanner;
    private readonly StagingClassificationStep _classification;
    private readonly StagingWriter _writer;
    private readonly PendingImportDiscarder _discarder;
    private readonly IDatabaseAccessorFactory _accessorFactory;
    private readonly PendingImportRepository _pendingImports;
    private readonly ImportJobRepository _jobs;
    private readonly JobCoordinator _coordinator;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<ScanJobRunner> _logger;

    public ScanJobRunner(
        DirectoryWalker walker,
        SourceFileScanner scanner,
        StagingClassificationStep classification,
        StagingWriter writer,
        PendingImportDiscarder discarder,
        IDatabaseAccessorFactory accessorFactory,
        PendingImportRepository pendingImports,
        ImportJobRepository jobs,
        JobCoordinator coordinator,
        TimeProvider timeProvider,
        ILogger<ScanJobRunner> logger)
    {
        _walker = walker;
        _scanner = scanner;
        _classification = classification;
        _writer = writer;
        _discarder = discarder;
        _accessorFactory = accessorFactory;
        _pendingImports = pendingImports;
        _jobs = jobs;
        _coordinator = coordinator;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task RunAsync(RunningJob job, int pendingImportId, string root, bool prestructured)
    {
        var counters = new JobCounters();
        var errors = new List<JobErrorEntry>();
        var status = JobStatus.Failed;
        var cancellationToken = job.CancellationToken;

        try
        {
            _logger.LogInformation("Scan {JobId} started for {Root} (prestructured: {Prestructured})", job.JobId, root, prestructured);

            job.Progress.SetPhase("Listing files", 0);
            var walk = _walker.Walk(root, cancellationToken);

            job.Progress.SetPhase("Hashing", walk.Files.Count);
            var (files, fileWarnings) = await _scanner.ScanAsync(walk.Files, job.Progress, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();

            job.Progress.SetPhase("Classifying", 0);
            var aggregated = StagingAggregator.Aggregate(files, root, prestructured, _timeProvider.LocalTimeZone);
            var classified = _classification.Classify(aggregated);

            var unstagedWarnings = walk.Warnings.Concat(fileWarnings).ToList();
            job.Progress.SetPhase("Saving", classified.Count);
            _writer.Write(pendingImportId, classified, unstagedWarnings, job.Progress, cancellationToken);

            FillCounters(counters, walk.Files.Count, classified, unstagedWarnings.Count);
            status = counters.Warnings > 0 ? JobStatus.CompletedWithErrors : JobStatus.Completed;

            using var accessor = _accessorFactory.Create();
            accessor.ExecuteInTransaction(tx =>
            {
                _pendingImports.SetStatus(tx, PendingImportStatus.Ready);
                _jobs.Finish(tx, job.JobId, status, counters, errors, Now());
            });
            _logger.LogInformation("Scan {JobId} finished: {Items} items, {Warnings} warnings", job.JobId, classified.Count, counters.Warnings);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            status = JobStatus.Cancelled;
            _logger.LogInformation("Scan {JobId} was cancelled", job.JobId);
            DiscardAndFinish(job.JobId, status, counters, errors);
        }
        catch (Exception exception)
        {
            status = JobStatus.Failed;
            _logger.LogError(exception, "Scan {JobId} failed", job.JobId);
            errors.Add(new JobErrorEntry(null, exception.Message));
            DiscardAndFinish(job.JobId, status, counters, errors);
        }
        finally
        {
            _coordinator.Finish(job, status);
        }
    }

    private void DiscardAndFinish(int jobId, JobStatus status, JobCounters counters, List<JobErrorEntry> errors)
    {
        try
        {
            using var accessor = _accessorFactory.Create();
            _discarder.Discard(accessor);
            accessor.ExecuteInTransaction(tx => _jobs.Finish(tx, jobId, status, counters, errors, Now()));
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Could not clean up after scan {JobId}", jobId);
        }
    }

    private static void FillCounters(JobCounters counters, int scannedFiles, List<ClassifiedStagedItem> classified, int unstagedWarnings)
    {
        counters.Scanned = scannedFiles;
        counters.New = classified.Count(c => c.Classification.Kind == StagedItemKind.New);
        counters.KnownIrrelevant = classified.Count(c => c.Classification.Kind == StagedItemKind.KnownIrrelevant);
        counters.AlreadyInLibrary = classified.Count(c => c.Classification.Kind == StagedItemKind.AlreadyInLibrary);
        counters.Duplicates = classified.Sum(c => c.Item.DuplicateCount);
        counters.Warnings = unstagedWarnings + classified.Sum(c => c.Item.Warnings.Count);
    }

    private DateTime Now()
    {
        return _timeProvider.GetUtcNow().UtcDateTime;
    }
}
