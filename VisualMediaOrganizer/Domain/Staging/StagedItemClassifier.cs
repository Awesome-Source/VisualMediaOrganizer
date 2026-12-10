using VisualMediaOrganizer.Domain.Common;

namespace VisualMediaOrganizer.Domain.Staging;

public sealed record StagingClassification(
    StagedItemKind Kind,
    StagingDecision Decision,
    int? CollectionId);

/// <summary>Determines the kind and the initial decision of a staged item.</summary>
public static class StagedItemClassifier
{
    /// <param name="collectionIdFor">
    /// Returns the id of the collection with (year, normalized name). The collections of all prefilled names exist
    /// by the time the items are classified.
    /// </param>
    public static StagingClassification Classify(
        AggregatedStagedItem item,
        bool isInLibrary,
        bool isKnownIrrelevant,
        Func<int, string, int> collectionIdFor)
    {
        if (isInLibrary)
        {
            return new StagingClassification(StagedItemKind.AlreadyInLibrary, StagingDecision.Undecided, null);
        }

        if (isKnownIrrelevant)
        {
            return new StagingClassification(StagedItemKind.KnownIrrelevant, StagingDecision.Irrelevant, null);
        }

        if (item.PrefillCollectionName == null)
        {
            return new StagingClassification(StagedItemKind.New, StagingDecision.Undecided, null);
        }

        var collectionId = collectionIdFor(item.Year, SearchKey.From(item.PrefillCollectionName));
        return new StagingClassification(StagedItemKind.New, StagingDecision.Collection, collectionId);
    }
}
