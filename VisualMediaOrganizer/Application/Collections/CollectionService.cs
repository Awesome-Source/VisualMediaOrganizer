using VisualMediaOrganizer.Application.Library;
using VisualMediaOrganizer.Domain.Collections;
using VisualMediaOrganizer.Domain.Common;
using VisualMediaOrganizer.Domain.Paths;
using VisualMediaOrganizer.Infrastructure.Database.Repositories;
using VisualMediaOrganizer.Infrastructure.FileSystem;
using VisualMediaOrganizer.Infrastructure.Store;

namespace VisualMediaOrganizer.Application.Collections;

/// <summary>Create, rename (renames the folders), merge (same year) and delete collections (spec 3.3, 6.2).</summary>
public sealed class CollectionService
{
    private readonly LibraryActionScope _scope;
    private readonly CollectionRepository _collections;
    private readonly CollectionResolver _collectionResolver;
    private readonly MediaItemRepository _mediaItems;
    private readonly IrrelevantItemRepository _irrelevantItems;
    private readonly StagedItemRepository _stagedItems;
    private readonly MediaItemRelocator _relocator;
    private readonly MediaStorePaths _paths;
    private readonly IFileSystem _fileSystem;

    public CollectionService(
        LibraryActionScope scope,
        CollectionRepository collections,
        CollectionResolver collectionResolver,
        MediaItemRepository mediaItems,
        IrrelevantItemRepository irrelevantItems,
        StagedItemRepository stagedItems,
        MediaItemRelocator relocator,
        MediaStorePaths paths,
        IFileSystem fileSystem)
    {
        _scope = scope;
        _collections = collections;
        _collectionResolver = collectionResolver;
        _mediaItems = mediaItems;
        _irrelevantItems = irrelevantItems;
        _stagedItems = stagedItems;
        _relocator = relocator;
        _paths = paths;
        _fileSystem = fileSystem;
    }

    public Collection Create(int year, string name)
    {
        return _scope.Run(movesFiles: false, (tx, now) => _collectionResolver.CreateNew(tx, year, name, now));
    }

    /// <summary>
    /// Renames the collection and its folders in library/ and trash/, updating the stored paths of the affected items
    /// in the same transaction. Staged decisions follow automatically (they reference the collection by id).
    /// </summary>
    public Collection Rename(int collectionId, string newName)
    {
        return _scope.Run(movesFiles: true, (tx, now, changes) =>
        {
            var collection = _collectionResolver.Require(tx, collectionId);
            if (string.Equals(collection.Name, newName, StringComparison.Ordinal))
            {
                return collection;
            }

            CollectionNameValidator.EnsureValid(newName);
            var existing = _collections.GetByYearAndNormalizedName(tx, collection.Year, SearchKey.From(newName));
            if (existing != null && existing.Id != collection.Id)
            {
                throw CollectionNameConflict.ExistingCollection(existing.Name, collection.Year);
            }

            var oldLibrary = StoredPaths.LibraryFolder(collection.Year, collection.Name);
            var newLibrary = StoredPaths.LibraryFolder(collection.Year, newName);
            var oldTrash = StoredPaths.TrashFolder(collection.Year, collection.Name);
            var newTrash = StoredPaths.TrashFolder(collection.Year, newName);

            var caseOnly = existing != null;
            if (!caseOnly)
            {
                EnsureTargetFolderUsable(newLibrary);
                EnsureTargetFolderUsable(newTrash);
            }

            _collections.Rename(tx, collection.Id, newName);
            _mediaItems.RewriteFolderPrefix(tx, oldLibrary, newLibrary, now);
            _irrelevantItems.RewriteFolderPrefix(tx, oldTrash, newTrash);
            changes.RenameFolder(oldLibrary, newLibrary);
            changes.RenameFolder(oldTrash, newTrash);
            return collection with { Name = newName, NormalizedName = SearchKey.From(newName) };
        });
    }

    /// <summary>Merges the source collection into the target collection of the same year and deletes the source.</summary>
    public void Merge(int sourceCollectionId, int targetCollectionId)
    {
        if (sourceCollectionId == targetCollectionId)
        {
            throw new DomainValidationException("A collection cannot be merged into itself.");
        }

        _scope.Run(movesFiles: true, (tx, now, changes) =>
        {
            var source = _collectionResolver.Require(tx, sourceCollectionId);
            var target = _collectionResolver.Require(tx, targetCollectionId);
            if (source.Year != target.Year)
            {
                throw new DomainValidationException("Collections can only be merged within the same year.");
            }

            foreach (var item in _mediaItems.GetByCollection(tx, source.Id))
            {
                _relocator.Relocate(tx, item, target, now, changes);
            }

            _stagedItems.RepointCollection(tx, source.Id, target.Id);
            _collections.Delete(tx, source.Id);
            changes.RemoveFolderAfterCommit(StoredPaths.LibraryFolder(source.Year, source.Name));
        });
    }

    /// <summary>Deletes a collection without library items and without staged decisions referencing it.</summary>
    public void Delete(int collectionId)
    {
        _scope.Run(movesFiles: false, (tx, now, changes) =>
        {
            var collection = _collectionResolver.Require(tx, collectionId);
            if (_mediaItems.CountByCollection(tx, collection.Id) > 0)
            {
                throw new DomainValidationException($"The collection '{collection.Name}' still contains library items.");
            }

            if (_stagedItems.CountReferencingCollection(tx, collection.Id) > 0)
            {
                throw new DomainValidationException($"The collection '{collection.Name}' is used by decisions in the pending import.");
            }

            _collections.Delete(tx, collection.Id);
            changes.RemoveFolderAfterCommit(StoredPaths.LibraryFolder(collection.Year, collection.Name));
        });
    }

    private void EnsureTargetFolderUsable(string relativeFolder)
    {
        var absolute = _paths.ToAbsolute(relativeFolder);
        if (_fileSystem.DirectoryExists(absolute) && _fileSystem.HasEntries(absolute))
        {
            throw new DomainValidationException($"The folder '{relativeFolder}' already exists and is not empty.");
        }
    }
}
