using VisualMediaOrganizer.Domain.Collections;
using VisualMediaOrganizer.Domain.Media;
using VisualMediaOrganizer.Domain.Paths;
using VisualMediaOrganizer.Domain.Tags;
using VisualMediaOrganizer.Infrastructure.Database;
using VisualMediaOrganizer.Infrastructure.Database.Repositories;
using VisualMediaOrganizer.Infrastructure.FileSystem;
using VisualMediaOrganizer.Infrastructure.Store;

namespace VisualMediaOrganizer.Application.Library;

/// <summary>
/// Marks library items irrelevant (rule 4.4): in one transaction each item leaves the library with its tags,
/// becomes an IrrelevantItem pointing into trash/, and its file moves to the trash.
/// </summary>
public sealed class MarkIrrelevantService
{
    private readonly LibraryActionScope _scope;
    private readonly MediaItemRepository _mediaItems;
    private readonly IrrelevantItemRepository _irrelevantItems;
    private readonly CollectionRepository _collections;
    private readonly TagRepository _tags;
    private readonly MediaTagRepository _mediaTags;
    private readonly TargetPathResolver _targetPathResolver;

    public MarkIrrelevantService(
        LibraryActionScope scope,
        MediaItemRepository mediaItems,
        IrrelevantItemRepository irrelevantItems,
        CollectionRepository collections,
        TagRepository tags,
        MediaTagRepository mediaTags,
        TargetPathResolver targetPathResolver)
    {
        _scope = scope;
        _mediaItems = mediaItems;
        _irrelevantItems = irrelevantItems;
        _collections = collections;
        _tags = tags;
        _mediaTags = mediaTags;
        _targetPathResolver = targetPathResolver;
    }

    /// <summary>Returns the ids of the new IrrelevantItem rows, in the order of the selected items.</summary>
    public IReadOnlyList<int> MarkIrrelevant(IReadOnlyCollection<int> ids)
    {
        MediaSelection.RequireIds(ids);

        return _scope.Run(movesFiles: true, (tx, now, changes) =>
        {
            var selectionId = MediaSelection.Create(tx, ids, now);
            var items = _mediaItems.GetBySelection(tx, selectionId);
            var affectedLabels = _mediaTags.TagIdsOnSelection(tx, TagKind.Label, selectionId);
            var affectedPeople = _mediaTags.TagIdsOnSelection(tx, TagKind.Person, selectionId);
            var affectedLocations = _mediaTags.TagIdsOnSelection(tx, TagKind.Location, selectionId);
            var collections = new Dictionary<int, Collection>();
            var irrelevantIds = new List<int>();

            foreach (var item in items)
            {
                if (!collections.TryGetValue(item.CollectionId, out var collection))
                {
                    collection = _collections.GetById(tx, item.CollectionId)!;
                    collections[item.CollectionId] = collection;
                }

                var trashPath = _targetPathResolver.ResolveFree(
                    StoredPaths.TrashFolder(item.File.Year, collection.Name),
                    item.File.FileName,
                    key => _irrelevantItems.StoredPathKeyExists(tx, key));

                var irrelevantId = _irrelevantItems.Insert(tx, item.File, trashPath, item.ImportJobId, now);
                changes.MoveFile(item.StoredPath, trashPath);
                _mediaItems.Delete(tx, item.Id); // cascades to its tag joins
                irrelevantIds.Add(irrelevantId);
            }

            SelectionWriter.Delete(tx, selectionId);
            _tags.RecountUsage(tx, TagKind.Label, affectedLabels);
            _tags.RecountUsage(tx, TagKind.Person, affectedPeople);
            _tags.RecountUsage(tx, TagKind.Location, affectedLocations);
            return (IReadOnlyList<int>)irrelevantIds;
        });
    }
}
