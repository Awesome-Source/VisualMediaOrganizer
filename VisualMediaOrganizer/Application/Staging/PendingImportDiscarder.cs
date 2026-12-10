using Apollo.Sqlite;
using VisualMediaOrganizer.Infrastructure.Database.Repositories;
using VisualMediaOrganizer.Infrastructure.FileSystem;

namespace VisualMediaOrganizer.Application.Staging;

/// <summary>Deletes the pending import with all staging rows and clears staging/thumbnails/.</summary>
public sealed class PendingImportDiscarder
{
    private readonly PendingImportRepository _pendingImports;
    private readonly StagingThumbnailFolder _stagingThumbnails;

    public PendingImportDiscarder(PendingImportRepository pendingImports, StagingThumbnailFolder stagingThumbnails)
    {
        _pendingImports = pendingImports;
        _stagingThumbnails = stagingThumbnails;
    }

    public void Discard(SqliteDataBaseAccessor accessor)
    {
        accessor.ExecuteInTransaction(_pendingImports.Delete);
        _stagingThumbnails.Clear();
    }
}
