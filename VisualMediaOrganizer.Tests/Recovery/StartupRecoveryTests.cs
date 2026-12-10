using VisualMediaOrganizer.Application.Recovery;
using VisualMediaOrganizer.Application.Staging;
using VisualMediaOrganizer.Domain.Jobs;
using VisualMediaOrganizer.Domain.Staging;
using VisualMediaOrganizer.Infrastructure.Database;
using VisualMediaOrganizer.Infrastructure.Database.Repositories;
using VisualMediaOrganizer.Tests.TestSupport;

namespace VisualMediaOrganizer.Tests.Recovery;

[TestClass]
public sealed class StartupRecoveryTests
{
    [TestMethod]
    public void RunningJobs_AreMarkedInterrupted()
    {
        using var store = new TestMediaStore();
        var jobId = 0;
        store.Write(tx => jobId = store.Get<ImportJobRepository>().Insert(tx, JobKind.Verify, null, TestFiles.Utc(2024)));

        store.Get<StartupRecovery>().Run();

        var job = store.Read(tx => store.Get<ImportJobRepository>().GetById(tx, jobId))!;
        Assert.AreEqual(JobStatus.Interrupted, job.Status);
        Assert.IsNotNull(job.FinishedUtc);
    }

    [TestMethod]
    public async Task AnInterruptedScan_IsDiscarded()
    {
        using var store = new TestMediaStore();
        var root = Path.Combine(store.SourceRoot, "s");
        store.Files.Create(root, "a.jpg", TestFiles.Utc(2023));
        await store.ScanAsync(root);
        store.Write(tx => store.Get<PendingImportRepository>().SetStatus(tx, PendingImportStatus.Scanning));

        store.Get<StartupRecovery>().Run();

        Assert.IsNull(store.GetPendingImport());
        Assert.AreEqual(0, store.Count("StagedItem"));
    }

    [TestMethod]
    public async Task AnInterruptedImport_StaysPendingAndItsTempFilesAreRemoved()
    {
        using var store = new TestMediaStore();
        var root = Path.Combine(store.SourceRoot, "s");
        store.Files.Create(root, "a.jpg", TestFiles.Utc(2023));
        await store.ScanAsync(root);
        var item = store.Staged("a.jpg");
        store.Get<StagingDecisionService>().AssignCollection([item.Id], null, "Trip");
        var tempFile = store.Files.Create(store.Absolute(Path.Combine("library", "2023", "Trip")), ".abc.vmo-tmp");
        store.Write(tx =>
        {
            var jobId = store.Get<ImportJobRepository>().Insert(tx, JobKind.Import, root, TestFiles.Utc(2024));
            store.Get<PendingImportRepository>().SetImporting(tx, jobId);
            store.Get<StagedItemRepository>().SetCopyTempPath(tx, item.Id, tempFile);
        });

        store.Get<StartupRecovery>().Run();

        var pending = store.GetPendingImport()!;
        Assert.AreEqual(PendingImportStatus.Ready, pending.Status);
        Assert.IsFalse(store.FileSystem.FileExists(tempFile));
        Assert.IsNull(store.Staged("a.jpg").CopyTempPath);
        Assert.AreEqual(JobStatus.Interrupted, store.Read(tx => store.Get<ImportJobRepository>().GetById(tx, pending.ImportJobId!.Value))!.Status);
    }

    [TestMethod]
    public void LeftoverSelectionsAndStagingThumbnails_AreDeleted()
    {
        using var store = new TestMediaStore();
        store.Write(tx => SelectionWriter.Create(tx, [1, 2, 3], TestFiles.Utc(2024)));
        store.Files.Create(store.Paths.StagingThumbnails, "x_small.jpg");

        store.Get<StartupRecovery>().Run();

        Assert.AreEqual(0, store.Count("Selection"));
        Assert.AreEqual(0, store.Count("SelectionItem"));
        Assert.IsTrue(store.FileSystem.DirectoryExists(store.Paths.StagingThumbnails));
        Assert.AreEqual(0, store.FileSystem.EnumerateFiles(store.Paths.StagingThumbnails, recursive: false).Count());
    }

    [TestMethod]
    public async Task StagingThumbnails_AreKeptWhileAPendingImportExists()
    {
        using var store = new TestMediaStore();
        var root = Path.Combine(store.SourceRoot, "s");
        store.Files.Create(root, "a.jpg", TestFiles.Utc(2023));
        await store.ScanAsync(root);
        var thumbnail = store.Files.Create(store.Paths.StagingThumbnails, "x_small.jpg");

        store.Get<StartupRecovery>().Run();

        Assert.IsTrue(store.FileSystem.FileExists(thumbnail));
    }
}
