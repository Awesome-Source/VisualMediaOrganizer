using VisualMediaOrganizer.Application.Jobs;

namespace VisualMediaOrganizer.Api.Jobs;

/// <summary>/api/jobs: the running jobs and the global SSE stream of the background-jobs indicator.</summary>
public static class JobEndpoints
{
    public static void Map(RouteGroupBuilder api)
    {
        var jobs = api.MapGroup("/jobs").WithTags("Background jobs");
        jobs.MapGet("", (JobQueryService queries) => queries.Overview());
        jobs.MapGet("/events", (JobEventStreams streams, IHostApplicationLifetime lifetime) =>
            TypedResults.ServerSentEvents(streams.GlobalAsync(lifetime.ApplicationStopping)));
    }
}
