using VisualMediaOrganizer.Domain.Media;
using VisualMediaOrganizer.Domain.Staging;
using VisualMediaOrganizer.Tests.TestSupport;

namespace VisualMediaOrganizer.Tests.Domain;

[TestClass]
public sealed class StagedItemClassifierTests
{
    private static AggregatedStagedItem Item(string? prefill)
    {
        var file = new ScannedFile(@"C:\src\a.jpg", "h1", 1, TestFiles.Utc(2023), TestFiles.Utc(2023), null, FileTypeRegistry.GetByExtension("jpg"));
        return new AggregatedStagedItem
        {
            Representative = file,
            SourcePaths = [file.FullPath],
            Year = 2023,
            PrefillCollectionName = prefill,
        };
    }

    /// <summary>A lookup that must not be consulted.</summary>
    private static int NoLookup(int year, string key) => throw new AssertFailedException($"Unexpected collection lookup for {year}/{key}.");

    [TestMethod]
    public void AlreadyInLibrary_NeedsNoDecision()
    {
        var result = StagedItemClassifier.Classify(Item("Holiday"), isInLibrary: true, isKnownIrrelevant: false, NoLookup);
        Assert.AreEqual(StagedItemKind.AlreadyInLibrary, result.Kind);
        Assert.AreEqual(StagingDecision.Undecided, result.Decision);
    }

    [TestMethod]
    public void KnownIrrelevant_IsPresetIrrelevantWithoutPrefill()
    {
        var result = StagedItemClassifier.Classify(Item("Holiday"), isInLibrary: false, isKnownIrrelevant: true, NoLookup);
        Assert.AreEqual(StagedItemKind.KnownIrrelevant, result.Kind);
        Assert.AreEqual(StagingDecision.Irrelevant, result.Decision);
        Assert.IsNull(result.CollectionId);
    }

    [TestMethod]
    public void Prefill_UsesTheCollectionOfTheYearByNormalizedName()
    {
        var result = StagedItemClassifier.Classify(
            Item("holiday"),
            false,
            false,
            (year, key) => year == 2023 && key == "HOLIDAY" ? 7 : throw new AssertFailedException($"Unexpected lookup {year}/{key}."));
        Assert.AreEqual(StagingDecision.Collection, result.Decision);
        Assert.AreEqual(7, result.CollectionId);
    }

    [TestMethod]
    public void NoPrefill_IsUndecided()
    {
        var result = StagedItemClassifier.Classify(Item(null), false, false, NoLookup);
        Assert.AreEqual(StagedItemKind.New, result.Kind);
        Assert.AreEqual(StagingDecision.Undecided, result.Decision);
        Assert.IsNull(result.CollectionId);
    }
}
