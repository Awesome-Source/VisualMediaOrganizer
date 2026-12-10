using VisualMediaOrganizer.Api.Common;
using VisualMediaOrganizer.Application.Importing;
using VisualMediaOrganizer.Application.Scanning;
using VisualMediaOrganizer.Application.Staging;

namespace VisualMediaOrganizer.Api.Imports;

/// <summary>/api/imports: start a scan, read, complete or cancel the pending import.</summary>
public static class ImportEndpoints
{
    public static void Map(RouteGroupBuilder api)
    {
        var imports = api.MapGroup("/imports").WithTags("Import");
        imports.MapPost("/scan", StartScan);
        imports.MapGet("/pending", GetPending);
        imports.MapDelete("/pending", CancelPending);
        imports.MapPost("/pending/complete", Complete);
    }

    private static IResult StartScan(ScanRequest request, ScanService scans)
    {
        var start = scans.Start(request.RootPath, request.Prestructured);
        return TypedResults.Accepted($"/api/imports/jobs/{start.JobId}", new JobStartedResponse(start.JobId));
    }

    /// <summary>The pending import, or 404; the 404 tells whether the last scan was interrupted by a stop of the app.</summary>
    private static IResult GetPending(PendingImportQueryService queries)
    {
        var state = queries.GetState();
        if (state != null)
        {
            return TypedResults.Ok(PendingImportResponse.From(state));
        }

        var interrupted = queries.LastScanWasInterrupted();
        return TypedResults.Problem(
            statusCode: StatusCodes.Status404NotFound,
            title: "Not found",
            detail: interrupted
                ? "No pending import exists. The last scan was interrupted and has to be started again."
                : StagingActionScope.NoPendingImport,
            extensions: new Dictionary<string, object?> { ["lastScanInterrupted"] = interrupted });
    }

    private static IResult CancelPending(PendingImportService service)
    {
        service.Cancel();
        return TypedResults.NoContent();
    }

    private static IResult Complete(ImportCompletionService service)
    {
        var start = service.Start();
        return TypedResults.Accepted($"/api/imports/jobs/{start.JobId}", new JobStartedResponse(start.JobId));
    }
}
