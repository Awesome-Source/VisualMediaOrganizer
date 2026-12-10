using VisualMediaOrganizer.Application.Guards;
using VisualMediaOrganizer.Application.Jobs;
using VisualMediaOrganizer.Domain.Jobs;
using VisualMediaOrganizer.Infrastructure.Database;
using VisualMediaOrganizer.Infrastructure.Database.Repositories;
using VisualMediaOrganizer.Infrastructure.Jobs;

namespace VisualMediaOrganizer.Application.Scanning;

/// <summary>Starts a scan: validates the root, checks the guards, creates the job and the pending import, and runs the scan in the background.</summary>
public sealed class ScanService
{
    private readonly ScanRootValidator _rootValidator;
    private readonly GuardService _guard;
    private readonly JobCoordinator _coordinator;
    private readonly IDatabaseAccessorFactory _accessorFactory;
    private readonly ImportJobRepository _jobs;
    private readonly PendingImportRepository _pendingImports;
    private readonly ScanJobRunner _runner;
    private readonly TimeProvider _timeProvider;

    public ScanService(
        ScanRootValidator rootValidator,
        GuardService guard,
        JobCoordinator coordinator,
        IDatabaseAccessorFactory accessorFactory,
        ImportJobRepository jobs,
        PendingImportRepository pendingImports,
        ScanJobRunner runner,
        TimeProvider timeProvider)
    {
        _rootValidator = rootValidator;
        _guard = guard;
        _coordinator = coordinator;
        _accessorFactory = accessorFactory;
        _jobs = jobs;
        _pendingImports = pendingImports;
        _runner = runner;
        _timeProvider = timeProvider;
    }

    public JobStart Start(string? rootPath, bool prestructured)
    {
        var root = _rootValidator.Validate(rootPath);
        var pendingImportId = 0;

        var job = _coordinator.Start(JobKind.Scan, _guard.EnsureCanStartScan, () =>
        {
            using var accessor = _accessorFactory.Create();
            return accessor.ExecuteInTransaction(tx =>
            {
                var now = _timeProvider.GetUtcNow().UtcDateTime;
                var jobId = _jobs.Insert(tx, JobKind.Scan, root, now);
                pendingImportId = _pendingImports.Insert(tx, root, prestructured, jobId, now).Id;
                return jobId;
            });
        });

        var completion = Task.Run(() => _runner.RunAsync(job, pendingImportId, root, prestructured));
        return new JobStart(job.JobId, completion);
    }
}
