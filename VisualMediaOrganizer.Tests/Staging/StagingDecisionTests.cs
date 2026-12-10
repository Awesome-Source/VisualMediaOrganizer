using VisualMediaOrganizer.Application.Collections;
using VisualMediaOrganizer.Application.Staging;
using VisualMediaOrganizer.Domain.Common;
using VisualMediaOrganizer.Domain.Staging;
using VisualMediaOrganizer.Tests.TestSupport;

namespace VisualMediaOrganizer.Tests.Staging;

[TestClass]
public sealed class StagingDecisionTests
{
    [TestMethod]
    public async Task NewCollectionName_CreatesTheCollectionImmediately()
    {
        using var store = new TestMediaStore();
        var root = Path.Combine(store.SourceRoot, "new");
        store.Files.Create(root, "a.jpg", TestFiles.Utc(2023));
        await store.ScanAsync(root);

        var result = store.Get<StagingDecisionService>().AssignCollection([store.Staged("a.jpg").Id], null, "Trip");

        Assert.AreEqual("Trip", result.CollectionName);
        Assert.AreEqual(1, store.Count("Collection", $"Id = {result.CollectionId} AND Year = 2023 AND Name = 'Trip'"));
        var item = store.Staged("a.jpg");
        Assert.AreEqual(StagingDecision.Collection, item.Decision);
        Assert.AreEqual(result.CollectionId, item.CollectionId);
    }

    [TestMethod]
    public async Task NewCollectionNameMatchingExactly_UsesTheExistingCollection()
    {
        using var store = new TestMediaStore();
        var existing = store.Get<CollectionService>().Create(2023, "Trip");
        var root = Path.Combine(store.SourceRoot, "exact");
        store.Files.Create(root, "a.jpg", TestFiles.Utc(2023));
        await store.ScanAsync(root);

        var result = store.Get<StagingDecisionService>().AssignCollection([store.Staged("a.jpg").Id], null, "Trip");

        Assert.AreEqual(existing.Id, result.CollectionId);
        Assert.AreEqual(1, store.Count("Collection"));
    }

    [TestMethod]
    public async Task NewCollectionNameDifferingOnlyInCase_IsRejectedNamingTheExistingCollection()
    {
        using var store = new TestMediaStore();
        store.Get<CollectionService>().Create(2023, "Holiday Italy");
        var root = Path.Combine(store.SourceRoot, "case");
        store.Files.Create(root, "a.jpg", TestFiles.Utc(2023));
        await store.ScanAsync(root);
        var id = store.Staged("a.jpg").Id;

        var error = AssertEx.Throws<DomainValidationException>(() =>
            store.Get<StagingDecisionService>().AssignCollection([id], null, "holiday italy"));

        Assert.AreEqual("A collection 'Holiday Italy' already exists in 2023.", error.Message);
        Assert.AreEqual(StagingDecision.Undecided, store.Staged("a.jpg").Decision);
        Assert.AreEqual(1, store.Count("Collection"));
    }
}
