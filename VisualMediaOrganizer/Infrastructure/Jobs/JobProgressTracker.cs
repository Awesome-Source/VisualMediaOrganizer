using VisualMediaOrganizer.Domain.Jobs;

namespace VisualMediaOrganizer.Infrastructure.Jobs;

/// <summary>Tracks the progress of one running job (phase, processed/total, current file, ETA) and publishes it throttled.</summary>
public sealed class JobProgressTracker
{
    private static readonly TimeSpan PublishInterval = TimeSpan.FromMilliseconds(250);

    private readonly object _lock = new();
    private readonly JobEventBus _bus;
    private readonly TimeProvider _timeProvider;
    private string _phase = "Starting";
    private int _processed;
    private int _total;
    private string? _currentFile;
    private JobStatus _status = JobStatus.Running;
    private long _phaseStartedTimestamp;
    private long _lastPublishedTimestamp;

    public JobProgressTracker(int jobId, JobKind kind, JobEventBus bus, TimeProvider timeProvider)
    {
        JobId = jobId;
        Kind = kind;
        _bus = bus;
        _timeProvider = timeProvider;
        _phaseStartedTimestamp = timeProvider.GetTimestamp();
    }

    public int JobId { get; }
    public JobKind Kind { get; }

    public void SetPhase(string phase, int total)
    {
        lock (_lock)
        {
            _phase = phase;
            _total = total;
            _processed = 0;
            _currentFile = null;
            _phaseStartedTimestamp = _timeProvider.GetTimestamp();
        }

        Publish(force: true);
    }

    public void Advance(string? currentFile)
    {
        lock (_lock)
        {
            _processed++;
            _currentFile = currentFile;
        }

        Publish(force: false);
    }

    public void Complete(JobStatus status)
    {
        lock (_lock)
        {
            _status = status;
            _currentFile = null;
        }

        Publish(force: true);
    }

    public JobProgressSnapshot Snapshot()
    {
        lock (_lock)
        {
            return new JobProgressSnapshot(JobId, Kind, _status, _phase, _processed, _total, _currentFile, EstimateRemainingSeconds());
        }
    }

    private double? EstimateRemainingSeconds()
    {
        if (_processed == 0 || _total <= _processed)
        {
            return null;
        }

        var elapsed = _timeProvider.GetElapsedTime(_phaseStartedTimestamp).TotalSeconds;
        return elapsed / _processed * (_total - _processed);
    }

    private void Publish(bool force)
    {
        lock (_lock)
        {
            var now = _timeProvider.GetTimestamp();
            if (!force && _timeProvider.GetElapsedTime(_lastPublishedTimestamp, now) < PublishInterval)
            {
                return;
            }

            _lastPublishedTimestamp = now;
        }

        _bus.Publish(new JobProgressEvent(Snapshot()));
    }
}
