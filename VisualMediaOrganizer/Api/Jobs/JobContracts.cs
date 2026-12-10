using System.Text.Json;
using VisualMediaOrganizer.Application.Jobs;
using VisualMediaOrganizer.Application.Maintenance;
using VisualMediaOrganizer.Domain.Jobs;
using VisualMediaOrganizer.Infrastructure.Jobs;

namespace VisualMediaOrganizer.Api.Jobs;

/// <summary>A job of the history with its counters, error log, verify report and (while running) its live progress.</summary>
public sealed record JobResponse(
    int Id,
    JobKind Kind,
    DateTime StartedUtc,
    DateTime? FinishedUtc,
    JobStatus Status,
    string? RootPath,
    JobCounters Counters,
    IReadOnlyList<JobErrorEntry> Errors,
    VerifyReport? Report,
    JobProgressSnapshot? Progress)
{
    public static JobResponse From(ImportJob job, JobProgressSnapshot? progress = null)
    {
        return new JobResponse(
            job.Id,
            job.Kind,
            job.StartedUtc,
            job.FinishedUtc,
            job.Status,
            job.RootPath,
            job.Counters,
            job.ErrorLogJson == null ? [] : JsonSerializer.Deserialize<List<JobErrorEntry>>(job.ErrorLogJson) ?? [],
            job.ReportJson == null ? null : JsonSerializer.Deserialize<VerifyReport>(job.ReportJson, JsonSerializerOptions.Web),
            progress);
    }

    public static JobResponse From(JobDetail detail)
    {
        return From(detail.Job, detail.Progress);
    }
}
