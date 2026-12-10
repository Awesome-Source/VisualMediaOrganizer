using Apollo.Core.Interfaces;
using VisualMediaOrganizer.Domain.Collections;
using VisualMediaOrganizer.Domain.Media;
using VisualMediaOrganizer.Domain.Paths;
using VisualMediaOrganizer.Infrastructure.Database.Repositories;
using VisualMediaOrganizer.Infrastructure.FileSystem;
using VisualMediaOrganizer.Infrastructure.Store;

namespace VisualMediaOrganizer.Application.Library;

/// <summary>
/// Moves a library item into a collection: changes year, collection and stored path together in the caller's
/// transaction (name collisions get a suffix) and adds the file move to the action's changes.
/// </summary>
public sealed class MediaItemRelocator
{
    private readonly MediaItemRepository _mediaItems;
    private readonly TargetPathResolver _targetPathResolver;

    public MediaItemRelocator(MediaItemRepository mediaItems, TargetPathResolver targetPathResolver)
    {
        _mediaItems = mediaItems;
        _targetPathResolver = targetPathResolver;
    }

    /// <summary>Returns false if the item already is in the collection.</summary>
    public bool Relocate(IWithinTransactionExecutor tx, MediaItem item, Collection target, DateTime nowUtc, StoreChanges changes)
    {
        if (item.CollectionId == target.Id && item.File.Year == target.Year)
        {
            return false;
        }

        var folder = StoredPaths.LibraryFolder(target.Year, target.Name);
        var newPath = _targetPathResolver.ResolveFree(
            folder,
            item.File.FileName,
            key => _mediaItems.StoredPathKeyExists(tx, key, excludeId: item.Id));

        _mediaItems.UpdatePlacement(tx, item.Id, target.Year, target.Id, newPath, nowUtc);
        changes.MoveFile(item.StoredPath, newPath);
        return true;
    }
}
