using VisualMediaOrganizer.Api.Common;
using VisualMediaOrganizer.Application.Maintenance;

namespace VisualMediaOrganizer.Api.Maintenance;

/// <summary>/api/maintenance: verify store (background job), back up DB, rebuild thumbnails, empty trash.</summary>
public static class MaintenanceEndpoints
{
    public static void Map(RouteGroupBuilder api)
    {
        var maintenance = api.MapGroup("/maintenance").WithTags("Maintenance");

        maintenance.MapPost("/verify-store", (VerifyStoreService service) =>
        {
            var start = service.Start();
            return TypedResults.Accepted($"/api/imports/jobs/{start.JobId}", new JobStartedResponse(start.JobId));
        });

        maintenance.MapPost("/backup-db", (DatabaseBackupService service) => service.Backup());

        maintenance.MapPost("/rebuild-thumbnails", (RebuildThumbnailsService service) => new CountResponse(service.Rebuild()));

        maintenance.MapPost("/empty-trash", (EmptyTrashService service) => service.EmptyTrash());
    }
}
