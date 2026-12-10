using VisualMediaOrganizer.Application.Guards;
using VisualMediaOrganizer.Application.Importing;
using VisualMediaOrganizer.Application.Scanning;
using VisualMediaOrganizer.Application.Staging;
using VisualMediaOrganizer.Domain.Common;
using VisualMediaOrganizer.Domain.Jobs;
using VisualMediaOrganizer.Domain.Media;
using VisualMediaOrganizer.Domain.Staging;
using VisualMediaOrganizer.Infrastructure.Database.Repositories;
using VisualMediaOrganizer.Tests.TestSupport;

namespace VisualMediaOrganizer.Tests.Scanning;

[TestClass]
public sealed class ScanServiceTests
{
    [TestMethod]
    public async Task PrestructuredAcceptanceFolder_IsStagedAsExpected()
    {
        using var store = new TestMediaStore();
        var root = store.CreateAcceptanceSource();

        var jobId = await store.ScanAsync(root, prestructured: true);

        var items = store.StagedItems();
        Assert.AreEqual(27, items.Count);
        Assert.IsTrue(items.All(i => i.Kind == StagedItemKind.New));

        var holiday = items.Where(i => i.File.FileName.StartsWith("IMG_", StringComparison.Ordinal)).ToList();
        Assert.AreEqual(25, holiday.Count);
        var created = store.Read(tx => store.Get<CollectionRepository>().GetByYearAndNormalizedName(tx, 2023, "HOLIDAY ITALY"));
        Assert.IsNotNull(created, "The scan creates the detected collection.");
        Assert.AreEqual("Holiday Italy", created.Name);
        Assert.IsTrue(holiday.All(i => i.Decision == StagingDecision.Collection && i.CollectionId == created.Id && i.File.Year == 2023));

        Assert.AreEqual(StagingDecision.Undecided, store.Staged("random.jpg").Decision);
        Assert.AreEqual(StagingDecision.Undecided, store.Staged("video.mp4").Decision);
        Assert.AreEqual(MediaType.Video, store.Staged("video.mp4").File.MediaType);

        Assert.AreEqual(1, store.Count("StagedWarning", "Kind = 'NameTooLong' AND StagedItemId IS NULL"));
        Assert.AreEqual(PendingImportStatus.Ready, store.GetPendingImport()!.Status);

        var job = store.Read(tx => store.Get<ImportJobRepository>().GetById(tx, jobId))!;
        Assert.AreEqual(JobStatus.CompletedWithErrors, job.Status);
        Assert.AreEqual(28, job.Counters.Scanned);
        Assert.AreEqual(27, job.Counters.New);
        Assert.AreEqual(1, job.Counters.Warnings);

        // "Complete import" is not possible while items are undecided.
        AssertEx.Throws<GuardConflictException>(() => store.Get<ImportCompletionService>().Start());
    }

    [TestMethod]
    public async Task PendingImport_SurvivesAndBlocksANewScan()
    {
        using var store = new TestMediaStore();
        var root = store.CreateAcceptanceSource();
        await store.ScanAsync(root, prestructured: true);

        var error = AssertEx.Throws<GuardConflictException>(() => store.Get<ScanService>().Start(root, true));

        Assert.AreEqual(GuardService.PendingImportExists, error.Message);
        Assert.AreEqual(27, store.StagedItems().Count);
    }

    [TestMethod]
    public async Task Duplicates_BecomeOneItemWithAllSourcePaths()
    {
        using var store = new TestMediaStore();
        var root = Path.Combine(store.SourceRoot, "dups");
        store.Files.Create(Path.Combine(root, "copy"), "a.jpg", TestFiles.Utc(2024), "same content");
        var original = store.Files.Create(Path.Combine(root, "orig"), "a.jpg", TestFiles.Utc(2020), "same content");

        var jobId = await store.ScanAsync(root);

        var item = store.StagedItems().Single();
        Assert.AreEqual(2020, item.File.Year);
        var sources = store.Read(tx => store.Get<StagedItemRepository>().GetSourcePaths(tx, item.Id));
        Assert.AreEqual(2, sources.Count);
        Assert.AreEqual(original, sources[0]);
        Assert.AreEqual(1, store.Read(tx => store.Get<ImportJobRepository>().GetById(tx, jobId))!.Counters.Duplicates);
    }

    [TestMethod]
    public async Task KnownHashes_AreClassified()
    {
        using var store = new TestMediaStore();
        var seeder = new LibrarySeeder(store);
        seeder.AddItem(seeder.Collection(2023, "C"), "lib.jpg", content: "library content");
        var irrelevantSource = store.Files.Create(Path.Combine(store.SourceRoot, "first"), "junk.jpg", TestFiles.Utc(2023), "junk content");
        await store.ScanAsync(Path.Combine(store.SourceRoot, "first"));
        store.Get<StagingDecisionService>().MarkIrrelevant([store.Staged("junk.jpg").Id]);
        await store.CompleteImportAsync();

        var root = Path.Combine(store.SourceRoot, "second");
        store.Files.Create(root, "again-lib.jpg", TestFiles.Utc(2023), "library content");
        store.Files.Create(root, "again-junk.jpg", TestFiles.Utc(2023), "junk content");
        store.Files.Create(root, "new.jpg", TestFiles.Utc(2023));
        await store.ScanAsync(root);

        Assert.AreEqual(StagedItemKind.AlreadyInLibrary, store.Staged("again-lib.jpg").Kind);
        var junk = store.Staged("again-junk.jpg");
        Assert.AreEqual(StagedItemKind.KnownIrrelevant, junk.Kind);
        Assert.AreEqual(StagingDecision.Irrelevant, junk.Decision);
        Assert.AreEqual(StagedItemKind.New, store.Staged("new.jpg").Kind);
        Assert.IsTrue(store.FileSystem.FileExists(irrelevantSource), "Source files are never modified or deleted.");
    }

    [TestMethod]
    public async Task Prestructured_PrefillsAnExistingCollectionOfTheYear()
    {
        using var store = new TestMediaStore();
        var existing = store.Get<Application.Collections.CollectionService>().Create(2023, "Holiday Italy");
        var root = Path.Combine(store.SourceRoot, "pre");
        store.Files.Create(Path.Combine(root, "2023", "holiday italy"), "a.jpg", TestFiles.Utc(2023));

        await store.ScanAsync(root, prestructured: true);

        var item = store.StagedItems().Single();
        Assert.AreEqual(StagingDecision.Collection, item.Decision);
        Assert.AreEqual(existing.Id, item.CollectionId);
        Assert.AreEqual(1, store.Count("Collection"), "No second collection is created for a case variant.");
    }

    [TestMethod]
    public async Task FolderYear_WinsAndIsReported()
    {
        using var store = new TestMediaStore();
        var root = Path.Combine(store.SourceRoot, "pre");
        store.Files.Create(Path.Combine(root, "2023", "Trip"), "a.jpg", TestFiles.Utc(2021));

        await store.ScanAsync(root, prestructured: true);

        var item = store.StagedItems().Single();
        Assert.AreEqual(2023, item.File.Year);
        Assert.AreEqual(2021, item.File.FileTimestampUtc.Year);
        Assert.IsTrue(item.HasYearConflict);
        Assert.AreEqual(1, store.Count("StagedWarning", $"Kind = 'YearConflict' AND StagedItemId = {item.Id}"));
    }

    [TestMethod]
    public async Task BrowserUnsupportedFiles_AreStagedWithAWarning()
    {
        using var store = new TestMediaStore();
        var root = Path.Combine(store.SourceRoot, "heic");
        store.Files.Create(root, "IMG.HEIC", TestFiles.Utc(2023));
        store.Files.Create(root, "notes.txt", TestFiles.Utc(2023));

        await store.ScanAsync(root);

        var item = store.StagedItems().Single();
        Assert.IsTrue(item.IsBrowserUnsupported);
        Assert.AreEqual("heic", item.File.Extension);
        Assert.AreEqual(1, store.Count("StagedWarning", "Kind = 'BrowserUnsupported'"));
    }

    [TestMethod]
    public void InvalidRoots_AreRejected()
    {
        using var store = new TestMediaStore();
        var scans = store.Get<ScanService>();

        AssertEx.Throws<DomainValidationException>(() => scans.Start("relative\\path", false));
        AssertEx.Throws<DomainValidationException>(() => scans.Start(Path.Combine(store.SourceRoot, "missing"), false));
        AssertEx.Throws<DomainValidationException>(() => scans.Start(store.Files.Create(store.SourceRoot, "file.jpg"), false));
        var inside = AssertEx.Throws<DomainValidationException>(() => scans.Start(store.Paths.Trash, false));
        Assert.AreEqual(ScanRootValidator.InsideMediaStore, inside.Message);
        var containing = AssertEx.Throws<DomainValidationException>(() => scans.Start(store.BaseDirectory, false));
        Assert.AreEqual(ScanRootValidator.ContainsMediaStore, containing.Message);
        Assert.IsNull(store.GetPendingImport());
    }

    [TestMethod]
    public async Task CancellingThePendingImport_DiscardsAllStagingData()
    {
        using var store = new TestMediaStore();
        await store.ScanAsync(store.CreateAcceptanceSource(), prestructured: true);
        store.Files.Create(store.Paths.StagingThumbnails, "thumb_small.jpg");

        store.Get<PendingImportService>().Cancel();

        Assert.IsNull(store.GetPendingImport());
        Assert.AreEqual(0, store.Count("StagedItem"));
        Assert.AreEqual(0, store.Count("StagedSourceFile"));
        Assert.AreEqual(0, store.Count("StagedWarning"));
        Assert.AreEqual(0, store.FileSystem.EnumerateFiles(store.Paths.StagingThumbnails, recursive: false).Count());
        Assert.AreEqual(0, store.Count("MediaItem"));
    }
}
