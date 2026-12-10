using VisualMediaOrganizer.Api.Jobs;
using VisualMediaOrganizer.Domain.Staging;
using VisualMediaOrganizer.Infrastructure.Database;
using VisualMediaOrganizer.Infrastructure.Database.Queries;

namespace VisualMediaOrganizer.Api.Stats;

/// <summary>Global numbers for the dashboard, with the last import job.</summary>
public sealed record StatsResponse(
    int LibraryItems,
    int FullyProcessed,
    double FullyProcessedPercent,
    int IrrelevantItems,
    int Collections,
    PendingImportStatus? PendingImportStatus,
    int PendingImportItems,
    JobResponse? LastImport);

/// <summary>/api/years and /api/stats.</summary>
public static class StatsEndpoints
{
    public static void Map(RouteGroupBuilder api)
    {
        api.MapGet("/years", (ReadOnlyDatabase database, StatsQueryRepository stats) => database.Read(stats.Years))
            .WithTags("Stats");

        api.MapGet("/stats", (ReadOnlyDatabase database, StatsQueryRepository stats) =>
        {
            var global = database.Read(stats.Global);
            var percent = global.LibraryItems == 0 ? 0 : Math.Round(100.0 * global.FullyProcessed / global.LibraryItems, 1);
            return new StatsResponse(
                global.LibraryItems,
                global.FullyProcessed,
                percent,
                global.IrrelevantItems,
                global.Collections,
                global.PendingImportStatus,
                global.PendingImportItems,
                global.LastImport == null ? null : JobResponse.From(global.LastImport));
        }).WithTags("Stats");
    }
}
