using VisualMediaOrganizer.Domain.Common;
using VisualMediaOrganizer.Domain.Jobs;

namespace VisualMediaOrganizer.Infrastructure.Jobs;

/// <summary>
/// Knows which jobs run in this process (at most one per kind) and serializes guard checks with job starts.
/// Library actions hold a short lease, so an import completion or verify job never starts in the middle of one.
/// </summary>
public sealed class JobCoordinator
{
    private readonly object _lock = new();
    private readonly Dictionary<JobKind, RunningJob> _running = new();
    private readonly JobEventBus _bus;
    private readonly TimeProvider _timeProvider;
    private int _activeLeases;

    public JobCoordinator(JobEventBus bus, TimeProvider timeProvider)
    {
        _bus = bus;
        _timeProvider = timeProvider;
    }

    public bool IsRunning(JobKind kind)
    {
        lock (_lock)
        {
            return _running.ContainsKey(kind);
        }
    }

    public IReadOnlyList<RunningJob> RunningJobs
    {
        get
        {
            lock (_lock)
            {
                return _running.Values.ToList();
            }
        }
    }

    public RunningJob? Find(int jobId)
    {
        lock (_lock)
        {
            return _running.Values.FirstOrDefault(j => j.JobId == jobId);
        }
    }

    /// <summary>
    /// Checks the guard and registers the job atomically. <paramref name="createJob"/> persists the job and returns its id.
    /// </summary>
    public RunningJob Start(JobKind kind, Action guardCheck, Func<int> createJob)
    {
        lock (_lock)
        {
            if (kind is JobKind.Import or JobKind.Verify)
            {
                while (_activeLeases > 0)
                {
                    Monitor.Wait(_lock);
                }
            }

            guardCheck();
            if (_running.ContainsKey(kind))
            {
                throw new GuardConflictException($"A {kind.ToString().ToLowerInvariant()} job is already running.");
            }

            var jobId = createJob();
            var job = new RunningJob(jobId, kind, new JobProgressTracker(jobId, kind, _bus, _timeProvider));
            _running[kind] = job;
            return job;
        }
    }

    public void Finish(RunningJob job, JobStatus status)
    {
        lock (_lock)
        {
            if (_running.TryGetValue(job.Kind, out var current) && current == job)
            {
                _running.Remove(job.Kind);
            }
        }

        job.Progress.Complete(status);
        job.Cancellation.Dispose();
    }

    /// <summary>Requests cancellation of a running job. Returns false if no such job runs.</summary>
    public bool Cancel(int jobId)
    {
        var job = Find(jobId);
        if (job == null)
        {
            return false;
        }

        try
        {
            job.Cancellation.Cancel();
        }
        catch (ObjectDisposedException)
        {
            return false;
        }

        return true;
    }

    /// <summary>Checks the guard and enters a library action. Dispose the lease when the action's transaction is done.</summary>
    public IDisposable EnterAction(Action guardCheck)
    {
        lock (_lock)
        {
            guardCheck();
            _activeLeases++;
        }

        return new ActionLease(this);
    }

    private void ExitAction()
    {
        lock (_lock)
        {
            _activeLeases--;
            Monitor.PulseAll(_lock);
        }
    }

    private sealed class ActionLease(JobCoordinator coordinator) : IDisposable
    {
        private int _disposed;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) == 0)
            {
                coordinator.ExitAction();
            }
        }
    }
}
