using VisualMediaOrganizer.Application.Collections;
using VisualMediaOrganizer.Domain.Common;
using VisualMediaOrganizer.Infrastructure.Database;
using VisualMediaOrganizer.Infrastructure.Database.Repositories;

namespace VisualMediaOrganizer.Application.Library;

public sealed record AssignCollectionResult(int CollectionId, int MovedCount);

/// <summary>
/// Assigns library items to a collection of the same year and moves their files (rules 4.2, 4.8).
/// Atomic: either all items move or none (rule 4.10).
/// </summary>
public sealed class AssignCollectionService
{
    public const string SpansSeveralYears = "The selection spans several years. A collection can only be assigned to items of one year.";

    private readonly LibraryActionScope _scope;
    private readonly MediaItemRepository _mediaItems;
    private readonly CollectionResolver _collectionResolver;
    private readonly MediaItemRelocator _relocator;

    public AssignCollectionService(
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

    public AssignCollectionResult Assign(IReadOnlyCollection<int> ids, int? collectionId, string? newCollectionName)
    {
        MediaSelection.RequireIds(ids);
        if (collectionId.HasValue == (newCollectionName != null))
        {
            throw new DomainValidationException(CollectionResolver.ChooseOneTarget);
        }

        return _scope.Run(movesFiles: true, (tx, now, changes) =>
        {
            var selectionId = MediaSelection.Create(tx, ids, now);
            var items = _mediaItems.GetBySelection(tx, selectionId);

            var target = collectionId.HasValue
                ? _collectionResolver.Require(tx, collectionId.Value)
                : _collectionResolver.GetOrCreate(tx, SingleYear(items.Select(i => i.File.Year), ids), newCollectionName!, now);

            var offenders = items.Where(i => i.File.Year != target.Year).Select(i => i.Id).ToList();
            if (offenders.Count > 0)
            {
                throw new DomainValidationException(
                    $"The collection '{target.Name}' belongs to {target.Year}; some selected items are from another year.",
                    offenders);
            }

            var moved = items.Count(item => _relocator.Relocate(tx, item, target, now, changes));
            SelectionWriter.Delete(tx, selectionId);
            return new AssignCollectionResult(target.Id, moved);
        });
    }

    private static int SingleYear(IEnumerable<int> years, IEnumerable<int> ids)
    {
        var distinct = years.Distinct().ToList();
        if (distinct.Count != 1)
        {
            throw new DomainValidationException(SpansSeveralYears, ids);
        }

        return distinct[0];
    }
}
