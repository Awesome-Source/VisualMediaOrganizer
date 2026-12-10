using VisualMediaOrganizer.Domain.Jobs;

namespace VisualMediaOrganizer.Infrastructure.Jobs;

/// <summary>An event pushed to the background-jobs indicator (SSE in phase 2).</summary>
public abstract record JobEvent;

public sealed record JobProgressSnapshot(
    int JobId,
    JobKind Kind,
    JobStatus Status,
    string Phase,
    int Processed,
    int Total,
    string? CurrentFile,
    double? EtaSeconds);

public sealed record JobProgressEvent(JobProgressSnapshot Progress) : JobEvent;
