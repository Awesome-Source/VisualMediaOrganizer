namespace VisualMediaOrganizer.Domain.Jobs;

/// <summary>A background job in the history (scan, import or verify).</summary>
public sealed record ImportJob(
    int Id,
    JobKind Kind,
    DateTime StartedUtc,
    DateTime? FinishedUtc,
    JobStatus Status,
    string? RootPath,
    JobCounters Counters,
    string? ErrorLogJson,
    string? ReportJson);

/// <summary>One entry of a job's error log.</summary>
public sealed record JobErrorEntry(string? Path, string Message, int? ItemId = null);
