using VisualMediaOrganizer.Application.Collections;
using VisualMediaOrganizer.Application.Importing;
using VisualMediaOrganizer.Application.Library;
using VisualMediaOrganizer.Application.Staging;
using VisualMediaOrganizer.Domain.Common;
using VisualMediaOrganizer.Domain.Jobs;
using VisualMediaOrganizer.Domain.Paths;
using VisualMediaOrganizer.Domain.Staging;
using VisualMediaOrganizer.Infrastructure.Database.Repositories;
using VisualMediaOrganizer.Infrastructure.FileSystem;
using VisualMediaOrganizer.Tests.TestSupport;

namespace VisualMediaOrganizer.Tests.Importing;

[TestClass]
public sealed class ImportCompletionTests
{
    [TestMethod]
    public async Task AcceptanceImport_CopiesFilesAndClearsStaging()
    {
        using var store = new TestMediaStore();
        var root = store.CreateAcceptanceSource();
        await store.ScanAsync(root, prestructured: true);
        var decisions = store.Get<StagingDecisionService>();
        decisions.MarkIrrelevant([store.Staged("random.jpg").Id]);
        decisions.AssignCollection([store.Staged("video.mp4").Id], null, "Videos");

        var jobId = await store.CompleteImportAsync();

        var mediaItems = store.MediaItems();
        Assert.AreEqual(26, mediaItems.Count);
        foreach (var item in mediaItems.Where(i => i.File.FileName.StartsWith("IMG_", StringComparison.Ordinal)))
        {
            var target = store.Absolute(item.StoredPath);
            Assert.AreEqual(StoredPaths.LibraryFile(2023, "Holiday Italy", item.File.FileName), item.StoredPath);
            Assert.AreEqual(item.File.Sha256, store.Files.Sha256(target));
            Assert.AreEqual(store.Files.Sha256(Path.Combine(root, "2023", "Holiday Italy", item.File.FileName)), item.File.Sha256);
        }

        var video = mediaItems.Single(i => i.File.FileName == "video.mp4");
        Assert.AreEqual(StoredPaths.LibraryFile(2023, "Videos", "video.mp4"), video.StoredPath);
        Assert.IsTrue(store.FileSystem.FileExists(store.Absolute(video.StoredPath)));
        Assert.AreEqual(jobId, video.ImportJobId);

        var irrelevant = store.IrrelevantItems().Single();
        Assert.AreEqual("random.jpg", irrelevant.File.FileName);
        Assert.IsNull(irrelevant.StoredPath);

        Assert.IsNull(store.GetPendingImport());
        Assert.AreEqual(0, store.Count("StagedItem"));
        Assert.AreEqual(0, store.Count("StagedSourceFile"));
        Assert.AreEqual(0, store.Count("StagedWarning"));
        Assert.AreEqual(0, store.FileSystem.EnumerateEntries(store.Paths.StagingThumbnails).Count());
        Assert.AreEqual(JobStatus.Completed, store.Read(tx => store.Get<ImportJobRepository>().GetById(tx, jobId))!.Status);
        Assert.IsTrue(store.FileSystem.FileExists(Path.Combine(root, "2023", "random.jpg")), "Source files are never modified or deleted.");
    }

    [TestMethod]
    public async Task CopiesPreserveTheFileTimestamps()
    {
        using var store = new TestMediaStore();
        var root = Path.Combine(store.SourceRoot, "ts");
        var source = store.Files.Create(root, "a.jpg", TestFiles.Utc(2021, 4, 4));
        await store.ScanAsync(root);
        store.Get<StagingDecisionService>().AssignCollection([store.Staged("a.jpg").Id], null, "April");

        await store.CompleteImportAsync();

        var target = store.Absolute(store.MediaItems().Single().StoredPath);
        Assert.AreEqual(store.FileSystem.GetLastWriteTimeUtc(source), store.FileSystem.GetLastWriteTimeUtc(target));
        Assert.AreEqual(store.FileSystem.GetCreationTimeUtc(source), store.FileSystem.GetCreationTimeUtc(target));
    }

    [TestMethod]
    public async Task UndecidedItems_BlockTheCompletion()
    {
        using var store = new TestMediaStore();
        var root = Path.Combine(store.SourceRoot, "u");
        store.Files.Create(root, "a.jpg", TestFiles.Utc(2023));
        await store.ScanAsync(root);

        AssertEx.Throws<GuardConflictException>(() => store.Get<ImportCompletionService>().Start());
        Assert.AreEqual(PendingImportStatus.Ready, store.GetPendingImport()!.Status);
    }

    [TestMethod]
    public async Task OnlyAlreadyInLibraryItems_LeaveNothingToComplete()
    {
        using var store = new TestMediaStore();
        var seeder = new LibrarySeeder(store);
        seeder.AddItem(seeder.Collection(2023, "C"), "a.jpg", content: "known");
        var root = Path.Combine(store.SourceRoot, "known");
        store.Files.Create(root, "copy.jpg", TestFiles.Utc(2023), "known");
        await store.ScanAsync(root);

        var error = AssertEx.Throws<GuardConflictException>(() => store.Get<ImportCompletionService>().Start());
        Assert.AreEqual(ImportCompletionService.NothingToImport, error.Message);
    }

    [TestMethod]
    public async Task NameCollisionWithDifferentContent_GetsASuffix()
    {
        using var store = new TestMediaStore();
        var seeder = new LibrarySeeder(store);
        var trip = seeder.Collection(2023, "Trip");
        seeder.AddItem(trip, "a.jpg");
        var root = Path.Combine(store.SourceRoot, "c");
        store.Files.Create(root, "A.jpg", TestFiles.Utc(2023));
        await store.ScanAsync(root);
        store.Get<StagingDecisionService>().AssignCollection([store.Staged("A.jpg").Id], trip.Id, null);

        await store.CompleteImportAsync();

        var imported = store.MediaItems().Single(i => i.File.FileName == "A.jpg");
        Assert.AreEqual(StoredPaths.LibraryFile(2023, "Trip", "A (2).jpg"), imported.StoredPath);
        Assert.IsTrue(store.FileSystem.FileExists(store.Absolute(imported.StoredPath)));
    }

    [TestMethod]
    public async Task IdenticalContentAlreadyAtTheTarget_IsReused()
    {
        using var store = new TestMediaStore();
        var trip = store.Get<CollectionService>().Create(2023, "Trip");
        var root = Path.Combine(store.SourceRoot, "r");
        store.Files.Create(root, "a.jpg", TestFiles.Utc(2023), "same bytes");
        store.Files.Create(store.Absolute(StoredPaths.LibraryFolder(2023, "Trip")), "a.jpg", TestFiles.Utc(2023), "same bytes");
        await store.ScanAsync(root);
        store.Get<StagingDecisionService>().AssignCollection([store.Staged("a.jpg").Id], trip.Id, null);

        await store.CompleteImportAsync();

        Assert.AreEqual(StoredPaths.LibraryFile(2023, "Trip", "a.jpg"), store.MediaItems().Single().StoredPath);
        Assert.AreEqual(1, store.FileSystem.EnumerateFiles(store.Absolute(StoredPaths.LibraryFolder(2023, "Trip")), recursive: false).Count());
    }

    [TestMethod]
    public async Task ChangedSource_FailsOnlyThatItem()
    {
        using var store = new TestMediaStore();
        var root = Path.Combine(store.SourceRoot, "changed");
        var changed = store.Files.Create(root, "changed.jpg", TestFiles.Utc(2023));
        store.Files.Create(root, "fine.jpg", TestFiles.Utc(2023));
        await store.ScanAsync(root);
        store.Get<StagingDecisionService>().AssignCollection(store.StagedItems().Select(i => i.Id).ToList(), null, "Trip");
        store.Files.Overwrite(changed, "modified after the scan");

        var jobId = await store.CompleteImportAsync();

        Assert.AreEqual("fine.jpg", store.MediaItems().Single().File.FileName);
        var remaining = store.StagedItems().Single();
        Assert.AreEqual("changed.jpg", remaining.File.FileName);
        Assert.AreEqual(VerifiedFileCopier.SourceChangedMessage, remaining.ImportError);
        Assert.IsNull(remaining.CopyTempPath);
        Assert.AreEqual(PendingImportStatus.Ready, store.GetPendingImport()!.Status);
        Assert.AreEqual(JobStatus.CompletedWithErrors, store.Read(tx => store.Get<ImportJobRepository>().GetById(tx, jobId))!.Status);
        Assert.AreEqual(1, store.FileSystem.EnumerateEntries(store.Absolute(StoredPaths.LibraryFolder(2023, "Trip"))).Count(), "No temp file is left behind.");
    }

    [TestMethod]
    public async Task MissingSource_FailsTheItemWhichStaysStaged()
    {
        using var store = new TestMediaStore();
        var root = Path.Combine(store.SourceRoot, "gone");
        var source = store.Files.Create(root, "a.jpg", TestFiles.Utc(2023));
        await store.ScanAsync(root);
        store.Get<StagingDecisionService>().AssignCollection([store.Staged("a.jpg").Id], null, "Trip");
        store.FileSystem.DeleteFile(source);

        await store.CompleteImportAsync();

        Assert.AreEqual(0, store.Count("MediaItem"));
        StringAssert.StartsWith(store.Staged("a.jpg").ImportError, "source unavailable");
        Assert.AreEqual(1, store.Count("Collection", "Name = 'Trip'"), "The collection was created when it was assigned and is kept.");
        Assert.IsNotNull(store.Staged("a.jpg").CollectionId);
    }

    [TestMethod]
    public async Task StaleCollectionDecision_RejectsTheCompletionAndListsTheItem()
    {
        using var store = new TestMediaStore();
        var trip = store.Get<CollectionService>().Create(2023, "Trip");
        var root = Path.Combine(store.SourceRoot, "stale");
        store.Files.Create(root, "a.jpg", TestFiles.Utc(2023));
        await store.ScanAsync(root);
        var item = store.Staged("a.jpg");
        store.Get<StagingDecisionService>().AssignCollection([item.Id], trip.Id, null);
        store.Write(tx => store.Get<StagedItemRepository>().UpdateFileTimestamp(tx, item.Id, TestFiles.Utc(2020), 2020));

        var error = AssertEx.Throws<DomainValidationException>(() => store.Get<ImportCompletionService>().Start());

        CollectionAssert.AreEqual(new[] { item.Id }, error.OffendingIds.ToArray());
        Assert.AreEqual(PendingImportStatus.Ready, store.GetPendingImport()!.Status);
        Assert.AreEqual(0, store.Count("ImportJob", "Kind = 'Import'"), "A rejected completion starts no job.");
    }

    [TestMethod]
    public async Task ALibraryActionJustBefore_DoesNotBlockTheCompletion()
    {
        using var store = new TestMediaStore();
        var seeder = new LibrarySeeder(store);
        var id = seeder.AddItem(seeder.Collection(2023, "C"), "lib.jpg");
        var root = Path.Combine(store.SourceRoot, "p");
        store.Files.Create(root, "a.jpg", TestFiles.Utc(2023));
        await store.ScanAsync(root);
        store.Get<StagingDecisionService>().MarkIrrelevant([store.Staged("a.jpg").Id]);
        store.Get<MarkIrrelevantService>().MarkIrrelevant([id]);

        await store.CompleteImportAsync();
        Assert.IsNull(store.GetPendingImport());
    }

    [TestMethod]
    public async Task TrashedItem_ComesBackToTheLibraryAndItsTrashFileIsDeleted()
    {
        using var store = new TestMediaStore();
        var seeder = new LibrarySeeder(store);
        var holiday = seeder.Collection(2023, "Holiday Italy");
        var id = seeder.AddItem(holiday, "a.jpg", content: "the trashed photo");
        store.Get<MarkIrrelevantService>().MarkIrrelevant([id]);
        var trashFile = store.Absolute(StoredPaths.TrashFile(2023, "Holiday Italy", "a.jpg"));
        Assert.IsTrue(store.FileSystem.FileExists(trashFile));

        var root = Path.Combine(store.SourceRoot, "restore");
        store.FileSystem.CreateDirectory(root);
        store.FileSystem.CopyFile(trashFile, Path.Combine(root, "a.jpg"), overwrite: false);
        await store.ScanAsync(root);
        var staged = store.Staged("a.jpg");
        Assert.AreEqual(StagedItemKind.KnownIrrelevant, staged.Kind);
        Assert.AreEqual(StagingDecision.Irrelevant, staged.Decision);
        store.Get<StagingDecisionService>().AssignCollection([staged.Id], holiday.Id, null);

        await store.CompleteImportAsync();

        Assert.AreEqual(StoredPaths.LibraryFile(2023, "Holiday Italy", "a.jpg"), store.MediaItems().Single().StoredPath);
        Assert.AreEqual(0, store.Count("IrrelevantItem"));
        Assert.IsFalse(store.FileSystem.FileExists(trashFile));
        Assert.IsFalse(store.FileSystem.DirectoryExists(store.Absolute(StoredPaths.TrashFolder(2023, "Holiday Italy"))));
    }

    [TestMethod]
    public async Task RescanningTheImportedFolder_ShowsAlreadyInLibraryAndCancelChangesNothing()
    {
        using var store = new TestMediaStore();
        var root = store.CreateAcceptanceSource(includeLongName: false);
        await store.ScanAsync(root, prestructured: true);
        var decisions = store.Get<StagingDecisionService>();
        decisions.MarkIrrelevant([store.Staged("random.jpg").Id]);
        decisions.AssignCollection([store.Staged("video.mp4").Id], null, "Videos");
        await store.CompleteImportAsync();

        await store.ScanAsync(root, prestructured: true);

        var items = store.StagedItems();
        Assert.AreEqual(26, items.Count(i => i.Kind == StagedItemKind.AlreadyInLibrary));
        Assert.AreEqual(StagedItemKind.KnownIrrelevant, store.Staged("random.jpg").Kind);

        store.Get<PendingImportService>().Cancel();

        Assert.AreEqual(26, store.Count("MediaItem"));
        Assert.AreEqual(0, store.Count("StagedItem"));
        Assert.IsNull(store.GetPendingImport());
    }
}
