using VisualMediaOrganizer.Application.Collections;
using VisualMediaOrganizer.Domain.Common;
using VisualMediaOrganizer.Infrastructure.Database;
using VisualMediaOrganizer.Infrastructure.Database.Repositories;

namespace VisualMediaOrganizer.Application.Library;

/// <summary>A new file timestamp; a collection of the new year is required when the year changes.</summary>
public sealed record FileTimestampChange(DateTime FileTimestampUtc, int? CollectionId = null, string? NewCollectionName = null);

public sealed record FileTimestampResult(int Year, int CollectionId, bool Moved);

/// <summary>
/// Edits the file timestamp of a library item (rule 4.9). Within the same year only the date changes; otherwise
/// timestamp, year and collection are saved together and the file is moved, or the whole change is rejected.
/// The file itself is never touched.
/// </summary>
public sealed class FileTimestampService
{
    private readonly LibraryActionScope _scope;
    private readonly MediaItemRepository _mediaItems;
    private readonly CollectionResolver _collectionResolver;
    private readonly MediaItemRelocator _relocator;

    public FileTimestampService(
        LibraryActionScope scope,
        MediaItemRepository mediaItems,
        CollectionResolver collectionResolver,
        MediaItemRelocator relocator)
    {
        _scope = scope;
        _mediaItems = mediaItems;
        _collectionResolver = collectionResolver;
        _relocator = relocator;
    }

    public FileTimestampResult Change(int mediaItemId, FileTimestampChange change)
    {
        var timestampUtc = DbTime.ToUtc(change.FileTimestampUtc);
        var newYear = LocalYear.Of(timestampUtc, _scope.LocalTimeZone);
        var current = _scope.Read(tx => _mediaItems.GetById(tx, mediaItemId))
            ?? throw new NotFoundException($"The media item {mediaItemId} does not exist.");
        var yearChanges = current.File.Year != newYear;

        return _scope.Run(movesFiles: yearChanges, (tx, now, changes) =>
        {
            var item = _mediaItems.GetById(tx, mediaItemId)
                ?? throw new NotFoundException($"The media item {mediaItemId} does not exist.");

            if (item.File.Year == newYear)
            {
                _mediaItems.UpdateFileTimestamp(tx, item.Id, timestampUtc, now);
                return new FileTimestampResult(item.File.Year, item.CollectionId, Moved: false);
            }

            if (!change.CollectionId.HasValue && change.NewCollectionName == null)
            {
                throw new DomainValidationException(
                    $"The new date is in {newYear}. Choose a collection of {newYear} for the item.",
                    [item.Id]);
            }

            var target = _collectionResolver.Resolve(tx, newYear, change.CollectionId, change.NewCollectionName, now);
            _mediaItems.UpdateFileTimestamp(tx, item.Id, timestampUtc, now);
            _relocator.Relocate(tx, item, target, now, changes);
            return new FileTimestampResult(newYear, target.Id, Moved: true);
        });
    }
}
