using VisualMediaOrganizer.Domain.Common;
using VisualMediaOrganizer.Domain.Jobs;
using VisualMediaOrganizer.Infrastructure.Database;
using VisualMediaOrganizer.Infrastructure.Database.Queries;
using VisualMediaOrganizer.Infrastructure.Database.Repositories;
using VisualMediaOrganizer.Infrastructure.Jobs;

namespace VisualMediaOrganizer.Application.Jobs;

/// <summary>The running jobs: what the background-jobs indicator shows.</summary>
public sealed record JobsOverview(IReadOnlyList<JobProgressSnapshot> RunningJobs);

/// <summary>A job from the history, with its live progress while it runs.</summary>
public sealed record JobDetail(ImportJob Job, JobProgressSnapshot? Progress);

/// <summary>Reads job state (running jobs, history) and cancels running jobs.</summary>
public sealed class JobQueryService
{
    public const string JobNotRunning = "The job is not running.";

    private readonly JobCoordinator _coordinator;
    private readonly ReadOnlyDatabase _database;
    private readonly ImportJobRepository _jobs;

    public JobQueryService(JobCoordinator coordinator, ReadOnlyDatabase database, ImportJobRepository jobs)
    {
        _coordinator = coordinator;
        _database = database;
        _jobs = jobs;
    }

    public JobsOverview Overview()
    {
        return new JobsOverview(_coordinator.RunningJobs.Select(job => job.Progress.Snapshot()).ToList());
    }

    /// <summary>The live progress of a job, or null if it does not run in this process.</summary>
    public JobProgressSnapshot? LiveProgress(int jobId)
    {
        return _coordinator.Find(jobId)?.Progress.Snapshot();
    }

    public JobDetail Get(int jobId)
    {
        var job = _database.Read(tx => _jobs.GetById(tx, jobId)) ?? throw new NotFoundException($"The job {jobId} does not exist.");
        return new JobDetail(job, LiveProgress(jobId));
    }

    public OffsetResult<ImportJob> List(int page, int pageSize)
    {
        return _database.Read(tx => new OffsetResult<ImportJob>(_jobs.List(tx, page, pageSize), _jobs.Count(tx)));
    }

    /// <summary>Requests cancellation: a scan discards the pending import, an import stops after the current file.</summary>
    public void Cancel(int jobId)
    {
        if (_coordinator.Cancel(jobId))
        {
            return;
        }

        _ = _database.Read(tx => _jobs.GetById(tx, jobId)) ?? throw new NotFoundException($"The job {jobId} does not exist.");
        throw new GuardConflictException(JobNotRunning);
    }
}
