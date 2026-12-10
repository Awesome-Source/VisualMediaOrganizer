using VisualMediaOrganizer.Application.Staging;
using VisualMediaOrganizer.Domain.Staging;
using VisualMediaOrganizer.Infrastructure.Database.Queries;
using VisualMediaOrganizer.Infrastructure.Database.Queries.Staging;
using VisualMediaOrganizer.Tests.TestSupport;

namespace VisualMediaOrganizer.Tests.Queries;

[TestClass]
public sealed class StagedQueryRepositoryTests
{
    [TestMethod]
    public async Task CountsTreeAndFilters_DescribeTheAcceptanceImport()
    {
        using var store = new TestMediaStore();
        var root = store.CreateAcceptanceSource();
        store.Files.Create(root, "IMG.HEIC", TestFiles.Utc(2023, 10));
        await store.ScanAsync(root, prestructured: true);
        var queries = store.Get<StagedQueryRepository>();

        var counts = store.Read(queries.Counts);
        Assert.AreEqual(28, counts.Total);
        Assert.AreEqual(28, counts.NeedingDecision);
        Assert.AreEqual(3, counts.Undecided);
        Assert.AreEqual(25, counts.DecidedCollection);
        Assert.AreEqual(2, counts.Warnings);
        Assert.AreEqual(1, counts.UnstagedFiles);

        var year = store.Read(queries.CollectionsTree).Single();
        Assert.AreEqual(2023, year.Year);
        Assert.AreEqual(28, year.ItemCount);
        var detected = year.Detected.Single();
        Assert.AreEqual("Holiday Italy", detected.Name);
        Assert.AreEqual(25, detected.ItemCount);
        var assigned = year.Assigned.Single();
        Assert.AreEqual("Holiday Italy", assigned.Name);
        Assert.IsNotNull(assigned.CollectionId, "The scan created the detected collection.");
        Assert.AreEqual($"c:{assigned.CollectionId}", assigned.Filter);

        var byNode = new StagedItemFilter { Collection = StagedCollectionNode.Parse(assigned.Filter) };
        Assert.AreEqual(25, store.Read(tx => queries.Page(tx, byNode, ListSort.Default, null, 100)).TotalCount);

        var withWarning = store.Read(tx => queries.Page(tx, new StagedItemFilter { HasWarning = true }, ListSort.Default, null, 100));
        Assert.AreEqual("IMG.HEIC", withWarning.Items.Single().FileName);

        var undecided = store.Read(tx => queries.Ids(tx, new StagedItemFilter { Decision = StagingDecision.Undecided }, ListSort.Default));
        Assert.AreEqual(3, undecided.Count);
    }

    [TestMethod]
    public async Task PendingState_ExplainsWhyCompletionIsBlocked()
    {
        using var store = new TestMediaStore();
        await store.ScanAsync(store.CreateAcceptanceSource(includeLongName: false), prestructured: true);
        var queries = store.Get<PendingImportQueryService>();

        var blocked = queries.GetState()!;
        Assert.IsFalse(blocked.CanComplete);
        StringAssert.Contains(blocked.CompleteBlockedReason, "2 item(s) are still undecided");

        var decisions = store.Get<StagingDecisionService>();
        decisions.MarkIrrelevant([store.Staged("random.jpg").Id]);
        decisions.MarkIrrelevant([store.Staged("video.mp4").Id]);

        var ready = queries.GetState()!;
        Assert.IsTrue(ready.CanComplete);
        Assert.IsNull(ready.CompleteBlockedReason);
    }

    [TestMethod]
    public async Task StagedDetail_ReportsSourceAvailability()
    {
        using var store = new TestMediaStore();
        var root = Path.Combine(store.SourceRoot, "s");
        var source = store.Files.Create(root, "a.jpg", TestFiles.Utc(2023));
        await store.ScanAsync(root);
        var id = store.Staged("a.jpg").Id;
        var queries = store.Get<PendingImportQueryService>();

        Assert.IsTrue(queries.Detail(id).IsSourceAvailable);
        store.FileSystem.DeleteFile(source);
        Assert.IsFalse(queries.Detail(id).IsSourceAvailable);
    }

    [TestMethod]
    public void NoPendingImport_ReportsAnInterruptedScan()
    {
        using var store = new TestMediaStore();
        var queries = store.Get<PendingImportQueryService>();
        Assert.IsNull(queries.GetState());
        Assert.IsFalse(queries.LastScanWasInterrupted());

        store.Write(tx => tx.ExecuteNonQuery(
            "INSERT INTO ImportJob (Kind, StartedUtcTicks, StartedUtcIso, Status) VALUES ('Scan', 1, 'x', 'Interrupted')"));
        Assert.IsTrue(queries.LastScanWasInterrupted());
    }

    [TestMethod]
    public async Task NeedsDecision_NeighborsAndLookup_FollowTheFilter()
    {
        using var store = new TestMediaStore();
        var seeder = new LibrarySeeder(store);
        seeder.AddItem(seeder.Collection(2023, "C"), "known.jpg", TestFiles.Utc(2023, 1), content: "known");
        var root = Path.Combine(store.SourceRoot, "s");
        store.Files.Create(root, "known.jpg", TestFiles.Utc(2023, 1), content: "known");
        store.Files.Create(root, "a.jpg", TestFiles.Utc(2023, 2));
        store.Files.Create(root, "b.jpg", TestFiles.Utc(2023, 3));
        store.Files.Create(root, "c.jpg", TestFiles.Utc(2023, 4));
        await store.ScanAsync(root);
        var queries = store.Get<StagedQueryRepository>();
        var needsDecision = new StagedItemFilter { NeedsDecision = true };
        int Id(string name) => store.Staged(name).Id;

        var ids = store.Read(tx => queries.Ids(tx, needsDecision, ListSort.Default));
        CollectionAssert.AreEqual(new[] { Id("a.jpg"), Id("b.jpg"), Id("c.jpg") }, ids);

        store.Get<StagingDecisionService>().MarkIrrelevant([Id("b.jpg")]);
        var undecided = needsDecision with { Decision = StagingDecision.Undecided };

        var neighbors = store.Read(tx => queries.Neighbors(tx, undecided, ListSort.Default, Id("b.jpg")));
        Assert.AreEqual(new NeighborIds(Id("a.jpg"), Id("c.jpg")), neighbors);

        var lookup = store.Read(tx => queries.Lookup(tx, undecided, ListSort.Default, [Id("c.jpg"), Id("b.jpg"), Id("known.jpg")]));
        CollectionAssert.AreEqual(new[] { Id("c.jpg") }, lookup.Items.Select(i => i.Id).ToArray());
        Assert.AreEqual(2, lookup.TotalCount);
    }
}
