using Microsoft.Data.Sqlite;
using VisualMediaOrganizer.Api.Jobs;
using VisualMediaOrganizer.Application.Jobs;
using VisualMediaOrganizer.Application.Library;
using VisualMediaOrganizer.Application.Maintenance;
using VisualMediaOrganizer.Domain.Jobs;
using VisualMediaOrganizer.Domain.Paths;
using VisualMediaOrganizer.Tests.TestSupport;

namespace VisualMediaOrganizer.Tests.Maintenance;

[TestClass]
public sealed class MaintenanceTests
{
    [TestMethod]
    public async Task VerifyStore_ReportsMissingCorruptAndOrphanFiles()
    {
        using var store = new TestMediaStore();
        var seeder = new LibrarySeeder(store);
        var collection = seeder.Collection(2023, "X");
        seeder.AddItem(collection, "ok.jpg");
        var missing = seeder.Item(seeder.AddItem(collection, "missing.jpg"));
        var corrupt = seeder.Item(seeder.AddItem(collection, "corrupt.jpg"));
        store.FileSystem.DeleteFile(store.Absolute(missing.StoredPath));
        store.Files.Overwrite(store.Absolute(corrupt.StoredPath), "changed on disk");
        store.Files.Create(store.Absolute(StoredPaths.LibraryFolder(2023, "X")), "orphan.jpg");

        var start = store.Get<VerifyStoreService>().Start();
        await start.Completion;

        var job = JobResponse.From(store.Get<JobQueryService>().Get(start.JobId));
        Assert.AreEqual(JobStatus.CompletedWithErrors, job.Status);
        Assert.AreEqual(3, job.Counters.Checked);
        CollectionAssert.AreEqual(new[] { missing.StoredPath }, job.Report!.Missing.ToArray());
        CollectionAssert.AreEqual(new[] { corrupt.StoredPath }, job.Report.Corrupt.ToArray());
        CollectionAssert.AreEqual(new[] { StoredPaths.LibraryFile(2023, "X", "orphan.jpg") }, job.Report.Orphan.ToArray());
    }

    [TestMethod]
    public async Task VerifyStore_OnAHealthyStore_Completes()
    {
        using var store = new TestMediaStore();
        var seeder = new LibrarySeeder(store);
        seeder.AddItem(seeder.Collection(2023, "X"), "ok.jpg");

        var start = store.Get<VerifyStoreService>().Start();
        await start.Completion;

        Assert.AreEqual(JobStatus.Completed, store.Get<JobQueryService>().Get(start.JobId).Job.Status);
    }

    [TestMethod]
    public void EmptyTrash_DeletesTheFilesAndKeepsTheItemsRemembered()
    {
        using var store = new TestMediaStore();
        var seeder = new LibrarySeeder(store);
        var collection = seeder.Collection(2023, "X");
        store.Get<MarkIrrelevantService>().MarkIrrelevant([seeder.AddItem(collection, "a.jpg"), seeder.AddItem(collection, "b.jpg")]);

        var result = store.Get<EmptyTrashService>().EmptyTrash();

        Assert.AreEqual(new EmptyTrashResult(2, 0), result);
        Assert.AreEqual(2, store.Count("IrrelevantItem", "StoredPath IS NULL AND StoredPathKey IS NULL"));
        Assert.IsFalse(store.FileSystem.DirectoryExists(store.Absolute(StoredPaths.TrashFolder(2023, "X"))));
    }

    [TestMethod]
    public void EmptyTrash_KeepsAFileThatCannotBeDeleted()
    {
        using var store = new TestMediaStore();
        var seeder = new LibrarySeeder(store);
        var collection = seeder.Collection(2023, "X");
        store.Get<MarkIrrelevantService>().MarkIrrelevant([seeder.AddItem(collection, "a.jpg"), seeder.AddItem(collection, "b.jpg")]);
        var locked = StoredPaths.TrashFile(2023, "X", "b.jpg");
        store.FileSystem.Lock(store.Absolute(locked));

        var result = store.Get<EmptyTrashService>().EmptyTrash();

        Assert.AreEqual(new EmptyTrashResult(1, 1), result);
        Assert.AreEqual(locked, store.IrrelevantItems().Single(i => i.StoredPath != null).StoredPath);
        Assert.IsTrue(store.FileSystem.FileExists(store.Absolute(locked)));
    }

    [TestMethod]
    public void Backup_CreatesAReadableCopyOfTheDatabase()
    {
        using var store = new TestMediaStore();
        new LibrarySeeder(store).Collection(2023, "X");

        var result = store.Get<DatabaseBackupService>().Backup();

        var path = store.Absolute(result.RelativePath);
        StringAssert.StartsWith(result.RelativePath, "db_backups");
        StringAssert.Contains(Path.GetFileName(path), "VisualMediaOrganizer_20240601_120000");
        Assert.IsTrue(store.FileSystem.FileExists(path));
        using var connection = new SqliteConnection(store.Database.BackupConnectionString(path));
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM Collection";
        Assert.AreEqual(1L, command.ExecuteScalar());
    }

    [TestMethod]
    public void RebuildThumbnails_ClearsTheThumbnailFolder()
    {
        using var store = new TestMediaStore();
        store.Files.Create(Path.Combine(store.Paths.Thumbnails, "ab"), "abc_small.jpg");

        var deleted = store.Get<RebuildThumbnailsService>().Rebuild();

        Assert.AreEqual(1, deleted);
        Assert.IsTrue(store.FileSystem.DirectoryExists(store.Paths.Thumbnails));
        Assert.AreEqual(0, store.FileSystem.EnumerateEntries(store.Paths.Thumbnails).Count());
    }
}
