namespace VisualMediaOrganizer.Domain.Jobs;

public enum JobKind
{
    Scan,
    Import,
    Verify
}

public enum JobStatus
{
    Running,
    Completed,
    CompletedWithErrors,
    Cancelled,
    Failed,
    Interrupted
}
