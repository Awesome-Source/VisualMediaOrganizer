using Apollo.Core.Interfaces;
using VisualMediaOrganizer.Domain.Common;
using VisualMediaOrganizer.Domain.Staging;
using VisualMediaOrganizer.Infrastructure.Database;
using VisualMediaOrganizer.Infrastructure.Database.Repositories;

namespace VisualMediaOrganizer.Application.Scanning;

/// <summary>
/// Classifies aggregated items by hash (New / KnownIrrelevant / AlreadyInLibrary) and prefills the detected
/// collections of prestructured input. Missing collections are created first, in one transaction, so every
/// prefilled decision references an existing collection (spec 5.3).
/// </summary>
public sealed class StagingClassificationStep
{
    private readonly IDatabaseAccessorFactory _accessorFactory;
    private readonly KnownHashRepository _knownHashes;
    private readonly CollectionRepository _collections;
    private readonly TimeProvider _timeProvider;

    public StagingClassificationStep(
        IDatabaseAccessorFactory accessorFactory,
        KnownHashRepository knownHashes,
        CollectionRepository collections,
        TimeProvider timeProvider)
    {
        _accessorFactory = accessorFactory;
        _knownHashes = knownHashes;
        _collections = collections;
        _timeProvider = timeProvider;
    }

    public List<ClassifiedStagedItem> Classify(IReadOnlyList<AggregatedStagedItem> items)
    {
        var hashes = items.Select(i => i.Sha256).ToList();
        using var accessor = _accessorFactory.Create();
        var (inLibrary, irrelevant) = accessor.ExecuteInReadTransaction(tx =>
            (_knownHashes.FindInLibrary(tx, hashes), _knownHashes.FindIrrelevant(tx, hashes)));

        var prefills = items
            .Where(i => i.PrefillCollectionName != null && !inLibrary.Contains(i.Sha256) && !irrelevant.Contains(i.Sha256))
            .Select(i => (i.Year, Name: i.PrefillCollectionName!))
            .ToList();
        var collectionIds = accessor.ExecuteInTransaction(tx => EnsureCollections(tx, prefills));

        return items
            .Select(item => new ClassifiedStagedItem(
                item,
                StagedItemClassifier.Classify(
                    item,
                    inLibrary.Contains(item.Sha256),
                    irrelevant.Contains(item.Sha256),
                    (year, normalizedName) => collectionIds[(year, normalizedName)])))
            .ToList();
    }

    /// <summary>
    /// Returns the ids of all collections by (year, normalized name), after creating the prefilled ones that do not
    /// exist yet. An existing collection with the same normalized name is reused.
    /// </summary>
    private Dictionary<(int Year, string NormalizedName), int> EnsureCollections(
        IWithinTransactionExecutor tx,
        IEnumerable<(int Year, string Name)> prefills)
    {
        var collectionIds = _collections.GetAll(tx).ToDictionary(c => (c.Year, c.NormalizedName), c => c.Id);
        var now = _timeProvider.GetUtcNow().UtcDateTime;

        foreach (var (year, name) in prefills)
        {
            var key = (year, SearchKey.From(name));
            if (!collectionIds.ContainsKey(key))
            {
                collectionIds[key] = _collections.Insert(tx, year, name, now).Id;
            }
        }

        return collectionIds;
    }
}
