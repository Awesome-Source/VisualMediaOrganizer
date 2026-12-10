using System.Collections.Concurrent;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using VisualMediaOrganizer.Application.Scanning;
using VisualMediaOrganizer.Domain.Jobs;
using VisualMediaOrganizer.Domain.Paths;
using VisualMediaOrganizer.Infrastructure.Database;
using VisualMediaOrganizer.Infrastructure.Database.Repositories;
using VisualMediaOrganizer.Infrastructure.FileSystem;
using VisualMediaOrganizer.Infrastructure.Jobs;

namespace VisualMediaOrganizer.Application.Maintenance;

/// <summary>
/// Runs a Verify job: re-hashes every library file (missing, corrupt) and looks for files in library/ that no
/// MediaItem points to (orphans). Items are read in batches, never all at once. The report is stored with the job.
/// </summary>
public sealed class VerifyStoreRunner
{
    public const int BatchSize = 500;

    private readonly IDatabaseAccessorFactory _accessorFactory;
    private readonly MediaItemRepository _mediaItems;
    private readonly ImportJobRepository _jobs;
    private readonly MediaStorePaths _paths;
    private readonly IFileSystem _fileSystem;
    private readonly FileHasher _hasher;
    private readonly ScanOptions _options;
    private readonly JobCoordinator _coordinator;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<VerifyStoreRunner> _logger;

    public VerifyStoreRunner(
        IDatabaseAccessorFactory accessorFactory,
        MediaItemRepository mediaItems,
        ImportJobRepository jobs,
        MediaStorePaths paths,
        IFileSystem fileSystem,
        FileHasher hasher,
        ScanOptions options,
        JobCoordinator coordinator,
        TimeProvider timeProvider,
        ILogger<VerifyStoreRunner> logger)
    {
        _accessorFactory = accessorFactory;
        _mediaItems = mediaItems;
        _jobs = jobs;
        _paths = paths;
        _fileSystem = fileSystem;
        _hasher = hasher;
        _options = options;
        _coordinator = coordinator;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task RunAsync(RunningJob job)
    {
        var counters = new JobCounters();
        var errors = new List<JobErrorEntry>();
        var missing = new ConcurrentBag<string>();
        var corrupt = new ConcurrentBag<string>();
        var orphan = new List<string>();
        var status = JobStatus.Failed;
        var cancellationToken = job.CancellationToken;

        try
        {
            _logger.LogInformation("Store verification {JobId} started", job.JobId);
            counters.Checked = await CheckLibraryFilesAsync(job, missing, corrupt, cancellationToken);
            orphan.AddRange(FindOrphans(job, cancellationToken));
            status = missing.IsEmpty && corrupt.IsEmpty && orphan.Count == 0 ? JobStatus.Completed : JobStatus.CompletedWithErrors;
            _logger.LogInformation(
                "Store verification {JobId} finished: {Missing} missing, {Corrupt} corrupt, {Orphan} orphan files",
                job.JobId, missing.Count, corrupt.Count, orphan.Count);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            status = JobStatus.Cancelled;
            _logger.LogInformation("Store verification {JobId} was cancelled", job.JobId);
        }
        catch (Exception exception)
        {
            status = JobStatus.Failed;
            errors.Add(new JobErrorEntry(null, exception.Message));
            _logger.LogError(exception, "Store verification {JobId} failed", job.JobId);
        }
        finally
        {
            var report = new VerifyReport(Sorted(missing), Sorted(corrupt), Sorted(orphan));
            counters.Missing = report.Missing.Count;
            counters.Corrupt = report.Corrupt.Count;
            counters.Orphan = report.Orphan.Count;
            SaveResult(job.JobId, status, counters, errors, report);
            _coordinator.Finish(job, status);
        }
    }

    private async Task<int> CheckLibraryFilesAsync(
        RunningJob job,
        ConcurrentBag<string> missing,
        ConcurrentBag<string> corrupt,
        CancellationToken cancellationToken)
    {
        using var accessor = _accessorFactory.Create();
        var total = accessor.ExecuteInReadTransaction(_mediaItems.Count);
        job.Progress.SetPhase("Checking library files", total);

        var checkedCount = 0;
        var afterId = 0;
        while (true)
        {
            var lastId = afterId;
            var batch = accessor.ExecuteInReadTransaction(tx => _mediaItems.GetStoredFileBatch(tx, lastId, BatchSize));
            if (batch.Count == 0)
            {
                return checkedCount;
            }

            var parallelOptions = new ParallelOptions { MaxDegreeOfParallelism = _options.Parallelism, CancellationToken = cancellationToken };
            await Parallel.ForEachAsync(batch, parallelOptions, async (file, token) =>
            {
                var absolutePath = _paths.ToAbsolute(file.StoredPath);
                if (!_fileSystem.FileExists(absolutePath))
                {
                    missing.Add(file.StoredPath);
                }
                else if (!string.Equals(await HashOrNullAsync(absolutePath, token), file.Sha256, StringComparison.OrdinalIgnoreCase))
                {
                    corrupt.Add(file.StoredPath);
                }

                Interlocked.Increment(ref checkedCount);
                job.Progress.Advance(file.StoredPath);
            });

            afterId = batch[^1].Id;
        }
    }

    private async Task<string?> HashOrNullAsync(string path, CancellationToken cancellationToken)
    {
        try
        {
            return await _hasher.HashAsync(path, cancellationToken);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning("Could not read {Path} during verification: {Error}", path, exception.Message);
            return null;
        }
    }

    private List<string> FindOrphans(RunningJob job, CancellationToken cancellationToken)
    {
        job.Progress.SetPhase("Looking for orphan files", 0);
        var orphans = new List<string>();

        using var accessor = _accessorFactory.Create();
        foreach (var chunk in _fileSystem.EnumerateFiles(_paths.Library, recursive: true).Chunk(BatchSize))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var relativePaths = chunk.Select(_paths.ToRelative).ToList();
            var keys = relativePaths.Select(StoredPaths.Key).ToList();
            var known = accessor.ExecuteInReadTransaction(tx => _mediaItems.FindExistingStoredPathKeys(tx, keys));
            orphans.AddRange(relativePaths.Where(path => !known.Contains(StoredPaths.Key(path))));
            foreach (var path in relativePaths)
            {
                job.Progress.Advance(path);
            }
        }

        return orphans;
    }

    private void SaveResult(int jobId, JobStatus status, JobCounters counters, List<JobErrorEntry> errors, VerifyReport report)
    {
        try
        {
            using var accessor = _accessorFactory.Create();
            var reportJson = JsonSerializer.Serialize(report, JsonSerializerOptions.Web);
            accessor.ExecuteInTransaction(tx => _jobs.Finish(tx, jobId, status, counters, errors, _timeProvider.GetUtcNow().UtcDateTime, reportJson));
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Could not save the result of store verification {JobId}", jobId);
        }
    }

    private static List<string> Sorted(IEnumerable<string> paths)
    {
        return paths.Order(StringComparer.OrdinalIgnoreCase).ToList();
    }
}
