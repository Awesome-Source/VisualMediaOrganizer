using VisualMediaOrganizer.Application.Collections;
using VisualMediaOrganizer.Application.Guards;
using VisualMediaOrganizer.Application.Importing;
using VisualMediaOrganizer.Application.Library;
using VisualMediaOrganizer.Application.Maintenance;
using VisualMediaOrganizer.Application.Scanning;
using VisualMediaOrganizer.Application.Staging;
using VisualMediaOrganizer.Domain.Common;
using VisualMediaOrganizer.Domain.Jobs;
using VisualMediaOrganizer.Domain.Tags;
using VisualMediaOrganizer.Infrastructure.Jobs;
using VisualMediaOrganizer.Tests.TestSupport;

namespace VisualMediaOrganizer.Tests.Guards;

[TestClass]
public sealed class GuardServiceTests
{
    /// <summary>Registers a running job of the kind in the coordinator, as if it were running in the background.</summary>
    private static RunningJob FakeRunningJob(TestMediaStore store, JobKind kind)
    {
        return store.Get<JobCoordinator>().Start(kind, () => { }, () => 9000 + (int)kind);
    }

    [TestMethod]
    public void WhileAnImportRuns_LibraryActionsAreBlocked()
    {
        using var store = new TestMediaStore();
        var seeder = new LibrarySeeder(store);
        var a = seeder.Collection(2023, "A");
        var b = seeder.Collection(2023, "B");
        var id = seeder.AddItem(a, "a.jpg");
        FakeRunningJob(store, JobKind.Import);

        var error = AssertEx.Throws<GuardConflictException>(() => store.Get<AssignCollectionService>().Assign([id], b.Id, null));
        Assert.AreEqual(GuardService.ImportRunning, error.Message);
        AssertEx.Throws<GuardConflictException>(() => store.Get<MediaTaggingService>().Apply(TagKind.Label, new TagChangeRequest([id], Add: ["x"])));
        AssertEx.Throws<GuardConflictException>(() => store.Get<CollectionService>().Create(2023, "C"));
        AssertEx.Throws<GuardConflictException>(() => store.Get<Application.Tags.TagService>().Create(TagKind.Label, "x"));
        AssertEx.Throws<GuardConflictException>(() => store.Get<MarkIrrelevantService>().MarkIrrelevant([id]));
    }

    [TestMethod]
    public void WhileAVerifyRuns_OnlyFileMovingActionsAreBlocked()
    {
        using var store = new TestMediaStore();
        var seeder = new LibrarySeeder(store);
        var a = seeder.Collection(2023, "A");
        var b = seeder.Collection(2023, "B");
        var id = seeder.AddItem(a, "a.jpg");
        FakeRunningJob(store, JobKind.Verify);

        var error = AssertEx.Throws<GuardConflictException>(() => store.Get<AssignCollectionService>().Assign([id], b.Id, null));
        Assert.AreEqual(GuardService.VerifyRunning, error.Message);
        AssertEx.Throws<GuardConflictException>(() => store.Get<MarkIrrelevantService>().MarkIrrelevant([id]));
        AssertEx.Throws<GuardConflictException>(() => store.Get<CollectionService>().Rename(a.Id, "A2"));

        store.Get<MediaTaggingService>().Apply(TagKind.Label, new TagChangeRequest([id], Add: ["Beach"]));
        Assert.AreEqual(1, seeder.Item(id).LabelCount);
    }

    [TestMethod]
    public void WhileAScanRuns_ScanImportAndMaintenanceAreBlocked()
    {
        using var store = new TestMediaStore();
        FakeRunningJob(store, JobKind.Scan);

        AssertEx.Throws<GuardConflictException>(() => store.Get<ScanService>().Start(store.SourceRoot, false));
        AssertEx.Throws<GuardConflictException>(() => store.Get<ImportCompletionService>().Start());
        AssertEx.Throws<GuardConflictException>(() => store.Get<EmptyTrashService>().EmptyTrash());
    }

    [TestMethod]
    public async Task WhileAnImportRuns_StagingEditsAreBlocked()
    {
        using var store = new TestMediaStore();
        var root = Path.Combine(store.SourceRoot, "s");
        store.Files.Create(root, "a.jpg", TestFiles.Utc(2023));
        await store.ScanAsync(root);
        var stagedId = store.Staged("a.jpg").Id;
        FakeRunningJob(store, JobKind.Import);

        AssertEx.Throws<GuardConflictException>(() => store.Get<StagingDecisionService>().MarkIrrelevant([stagedId]));
        AssertEx.Throws<GuardConflictException>(() => store.Get<PendingImportService>().Cancel());
    }

    [TestMethod]
    public void VerifyAndCompletion_AreNotBlockedRightAfterALibraryAction()
    {
        using var store = new TestMediaStore();
        var seeder = new LibrarySeeder(store);
        var id = seeder.AddItem(seeder.Collection(2023, "A"), "a.jpg");
        var guard = store.Get<GuardService>();

        store.Get<MarkIrrelevantService>().MarkIrrelevant([id]);

        guard.EnsureCanStartVerify();
        guard.EnsureCanCompleteImport();
    }

    [TestMethod]
    public void FinishedJobs_NoLongerBlock()
    {
        using var store = new TestMediaStore();
        var job = FakeRunningJob(store, JobKind.Import);
        store.Get<JobCoordinator>().Finish(job, JobStatus.Completed);

        store.Get<CollectionService>().Create(2023, "C");
        Assert.AreEqual(1, store.Count("Collection"));
    }
}
