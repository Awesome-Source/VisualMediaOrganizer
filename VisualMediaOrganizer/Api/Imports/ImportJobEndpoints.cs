using VisualMediaOrganizer.Api.Common;
using VisualMediaOrganizer.Api.Jobs;
using VisualMediaOrganizer.Application.Jobs;

namespace VisualMediaOrganizer.Api.Imports;

/// <summary>/api/imports/jobs: the job history (scan, import, verify), one job, its SSE progress and cancel.</summary>
public static class ImportJobEndpoints
{
    public static void Map(RouteGroupBuilder api)
    {
        var jobs = api.MapGroup("/imports/jobs").WithTags("Import jobs");
        jobs.MapGet("", List);
        jobs.MapGet("/{id:int}", Get);
        jobs.MapGet("/{id:int}/events", Events);
        jobs.MapPost("/{id:int}/cancel", Cancel);
    }

    private static OffsetPageResponse<JobResponse> List(int? page, int? pageSize, JobQueryService jobs)
    {
        var pageNumber = Paging.Page(page);
        var size = Paging.PageSize(pageSize);
        var result = jobs.List(pageNumber, size);
        return new OffsetPageResponse<JobResponse>(result.Items.Select(job => JobResponse.From(job, jobs.LiveProgress(job.Id))).ToList(), result.TotalCount, pageNumber, size);
    }

    private static JobResponse Get(int id, JobQueryService jobs)
    {
        return JobResponse.From(jobs.Get(id));
    }

    /// <summary>SSE progress of one job; a finished job sends its final state and the stream closes.</summary>
    private static IResult Events(int id, JobQueryService jobs, JobEventStreams streams, IHostApplicationLifetime lifetime)
    {
        _ = jobs.Get(id); // 404 for unknown jobs before the stream starts
        return TypedResults.ServerSentEvents(streams.JobAsync(id, lifetime.ApplicationStopping));
    }

    private static IResult Cancel(int id, JobQueryService jobs)
    {
        jobs.Cancel(id);
        return TypedResults.Accepted((string?)null);
    }
}
