using Apollo.Core.Interfaces;
using VisualMediaOrganizer.Application.Collections;
using VisualMediaOrganizer.Domain.Common;
using VisualMediaOrganizer.Domain.Staging;
using VisualMediaOrganizer.Infrastructure.Database;
using VisualMediaOrganizer.Infrastructure.Database.Repositories;

namespace VisualMediaOrganizer.Application.Staging;

public sealed record StagedTimestampChange(DateTime FileTimestampUtc, int? CollectionId = null, string? NewCollectionName = null);

public sealed record StagedTimestampResult(int Year, StagingDecision Decision, string? Notice);

/// <summary>The collection a staging assignment resolved to.</summary>
public sealed record StagingAssignResult(int CollectionId, string CollectionName);

/// <summary>
/// Bulk decisions and timestamp edits in the pending import (spec 5.4). Atomic per request. A new collection name is
/// resolved like in the library: an existing collection with exactly that name is used, otherwise it is created.
/// </summary>
public sealed class StagingDecisionService
{
    public const string SpansSeveralYears = "The selection spans several years. A collection can only be assigned to items of one year.";
    public const string AlreadyInLibraryNeedsNoDecision = "Items already in the library need no decision.";

    private readonly StagingActionScope _scope;
    private readonly StagedItemRepository _stagedItems;
    private readonly CollectionRepository _collections;
    private readonly CollectionResolver _collectionResolver;

    public StagingDecisionService(
        StagingActionScope scope,
        StagedItemRepository stagedItems,
        CollectionRepository collections,
        CollectionResolver collectionResolver)
    {
        _scope = scope;
        _stagedItems = stagedItems;
        _collections = collections;
        _collectionResolver = collectionResolver;
    }

    public StagingAssignResult AssignCollection(IReadOnlyCollection<int> ids, int? collectionId, string? newCollectionName)
    {
        RequireIds(ids);
        return _scope.Run((tx, now) =>
        {
            var (selectionId, items) = LoadSelection(tx, ids, now);
            var years = items.Select(i => i.File.Year).Distinct().ToList();
            if (years.Count != 1)
            {
                throw new DomainValidationException(SpansSeveralYears, ids);
            }

            var collection = _collectionResolver.Resolve(tx, years[0], collectionId, newCollectionName, now);
            _stagedItems.SetDecisionOnSelection(tx, selectionId, StagingDecision.Collection, collection.Id);
            SelectionWriter.Delete(tx, selectionId);
            return new StagingAssignResult(collection.Id, collection.Name);
        });
    }

    public void MarkIrrelevant(IReadOnlyCollection<int> ids)
    {
        SetSimpleDecision(ids, StagingDecision.Irrelevant);
    }

    public void ClearDecision(IReadOnlyCollection<int> ids)
    {
        SetSimpleDecision(ids, StagingDecision.Undecided);
    }

    /// <summary>
    /// Edits the file timestamp of a staged item; the year follows the new date. A collection decision for the new
    /// year may be included. Without one, a collection decision of another year is cleared and a notice returned.
    /// </summary>
    public StagedTimestampResult ChangeFileTimestamp(int stagedItemId, StagedTimestampChange change)
    {
        var timestampUtc = DbTime.ToUtc(change.FileTimestampUtc);
        var newYear = LocalYear.Of(timestampUtc, _scope.LocalTimeZone);

        return _scope.Run((tx, now) =>
        {
            var item = _stagedItems.GetById(tx, stagedItemId)
                ?? throw new NotFoundException($"The staged item {stagedItemId} does not exist.");
            if (item.Kind == StagedItemKind.AlreadyInLibrary)
            {
                throw new DomainValidationException(AlreadyInLibraryNeedsNoDecision, [item.Id]);
            }

            _stagedItems.UpdateFileTimestamp(tx, item.Id, timestampUtc, newYear);

            if (change.CollectionId.HasValue || change.NewCollectionName != null)
            {
                var collection = _collectionResolver.Resolve(tx, newYear, change.CollectionId, change.NewCollectionName, now);
                _stagedItems.SetDecision(tx, item.Id, StagingDecision.Collection, collection.Id);
                return new StagedTimestampResult(newYear, StagingDecision.Collection, null);
            }

            if (item.Decision == StagingDecision.Collection && CollectionYear(tx, item) != newYear)
            {
                _stagedItems.SetDecision(tx, item.Id, StagingDecision.Undecided, null);
                return new StagedTimestampResult(
                    newYear,
                    StagingDecision.Undecided,
                    $"The collection decision was cleared because the year changed to {newYear}.");
            }

            return new StagedTimestampResult(newYear, item.Decision, null);
        });
    }

    private void SetSimpleDecision(IReadOnlyCollection<int> ids, StagingDecision decision)
    {
        RequireIds(ids);
        _scope.Run((tx, now) =>
        {
            var (selectionId, _) = LoadSelection(tx, ids, now);
            _stagedItems.SetDecisionOnSelection(tx, selectionId, decision, null);
            SelectionWriter.Delete(tx, selectionId);
            return 0;
        });
    }

    /// <summary>The year of the item's assigned collection, or null if it has none.</summary>
    private int? CollectionYear(IWithinTransactionExecutor tx, StagedItem item)
    {
        return item.CollectionId.HasValue ? _collections.GetById(tx, item.CollectionId.Value)?.Year : null;
    }

    private (int SelectionId, List<StagedItem> Items) LoadSelection(IWithinTransactionExecutor tx, IReadOnlyCollection<int> ids, DateTime nowUtc)
    {
        var selectionId = SelectionWriter.Create(tx, ids, nowUtc);
        var items = _stagedItems.GetBySelection(tx, selectionId);
        var missing = ids.Distinct().Except(items.Select(i => i.Id)).ToList();
        if (missing.Count > 0)
        {
            throw new NotFoundException("Some selected items are not in the pending import.", missing);
        }

        var alreadyInLibrary = items.Where(i => i.Kind == StagedItemKind.AlreadyInLibrary).Select(i => i.Id).ToList();
        if (alreadyInLibrary.Count > 0)
        {
            throw new DomainValidationException(AlreadyInLibraryNeedsNoDecision, alreadyInLibrary);
        }

        return (selectionId, items);
    }

    private static void RequireIds(IReadOnlyCollection<int>? ids)
    {
        if (ids == null || ids.Count == 0)
        {
            throw new DomainValidationException("No items were selected.");
        }
    }
}
