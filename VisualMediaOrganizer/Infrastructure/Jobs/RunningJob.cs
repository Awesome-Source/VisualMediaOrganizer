using VisualMediaOrganizer.Domain.Jobs;

namespace VisualMediaOrganizer.Infrastructure.Jobs;

/// <summary>A job that is currently running in this process, with its cancellation and progress.</summary>
public sealed class RunningJob
{
    public RunningJob(int jobId, JobKind kind, JobProgressTracker progress)
    {
        JobId = jobId;
        Kind = kind;
        Progress = progress;
    }

    public int JobId { get; }
    public JobKind Kind { get; }
    public JobProgressTracker Progress { get; }
    public CancellationTokenSource Cancellation { get; } = new();
    public CancellationToken CancellationToken => Cancellation.Token;
}
