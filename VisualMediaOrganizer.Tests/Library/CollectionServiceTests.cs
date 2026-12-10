using VisualMediaOrganizer.Application.Collections;
using VisualMediaOrganizer.Application.Library;
using VisualMediaOrganizer.Domain.Common;
using VisualMediaOrganizer.Domain.Paths;
using VisualMediaOrganizer.Tests.TestSupport;

namespace VisualMediaOrganizer.Tests.Library;

[TestClass]
public sealed class CollectionServiceTests
{
    [TestMethod]
    public void CreatingANameThatDiffersOnlyInCase_IsRejectedNamingTheExistingCollection()
    {
        using var store = new TestMediaStore();
        var collections = store.Get<CollectionService>();
        collections.Create(2023, "Italy 2023");

        var error = AssertEx.Throws<DomainValidationException>(() => collections.Create(2023, "italy 2023"));

        Assert.AreEqual("A collection 'Italy 2023' already exists in 2023.", error.Message);
    }

    [TestMethod]
    public void TheSameNameInAnotherYear_IsADifferentCollection()
    {
        using var store = new TestMediaStore();
        var collections = store.Get<CollectionService>();
        collections.Create(2023, "Summer");
        collections.Create(2022, "Summer");
        Assert.AreEqual(2, store.Count("Collection"));
    }

    [TestMethod]
    public void InvalidFolderNames_AreRejected()
    {
        using var store = new TestMediaStore();
        AssertEx.Throws<DomainValidationException>(() => store.Get<CollectionService>().Create(2023, "a/b"));
    }

    [TestMethod]
    public void Renaming_RenamesTheFoldersAndUpdatesThePaths()
    {
        using var store = new TestMediaStore();
        var seeder = new LibrarySeeder(store);
        var collection = seeder.Collection(2023, "Holiday Italy");
        var kept = seeder.AddItem(collection, "a.jpg");
        var trashed = seeder.AddItem(collection, "b.jpg");
        store.Get<MarkIrrelevantService>().MarkIrrelevant([trashed]);

        store.Get<CollectionService>().Rename(collection.Id, "Italy 2023");

        var item = seeder.Item(kept);
        Assert.AreEqual(StoredPaths.LibraryFile(2023, "Italy 2023", "a.jpg"), item.StoredPath);
        Assert.AreEqual(StoredPaths.TrashFile(2023, "Italy 2023", "b.jpg"), store.IrrelevantItems().Single().StoredPath);
        Assert.IsTrue(store.FileSystem.FileExists(store.Absolute(item.StoredPath)));
        Assert.IsFalse(store.FileSystem.DirectoryExists(store.Absolute(StoredPaths.LibraryFolder(2023, "Holiday Italy"))));
        Assert.IsTrue(store.FileSystem.FileExists(store.Absolute(StoredPaths.TrashFile(2023, "Italy 2023", "b.jpg"))));

        var error = AssertEx.Throws<DomainValidationException>(() => store.Get<CollectionService>().Create(2023, "italy 2023"));
        Assert.AreEqual("A collection 'Italy 2023' already exists in 2023.", error.Message);
    }

    [TestMethod]
    public void Renaming_IsRejectedWhenTheTargetFolderExistsAndIsNotEmpty()
    {
        using var store = new TestMediaStore();
        var seeder = new LibrarySeeder(store);
        var collection = seeder.Collection(2023, "A");
        store.Files.Create(store.Absolute(StoredPaths.LibraryFolder(2023, "B")), "stray.txt");

        AssertEx.Throws<DomainValidationException>(() => store.Get<CollectionService>().Rename(collection.Id, "B"));
        Assert.AreEqual("A", store.Read(tx => tx.ExecuteQuery("SELECT Name FROM Collection", r => r.GetString("Name"))).Single());
    }

    [TestMethod]
    public void CaseOnlyRename_RenamesTheFolder()
    {
        using var store = new TestMediaStore();
        var seeder = new LibrarySeeder(store);
        var collection = seeder.Collection(2023, "holiday");
        var id = seeder.AddItem(collection, "a.jpg");

        store.Get<CollectionService>().Rename(collection.Id, "Holiday");

        var folders = store.FileSystem.EnumerateDirectories(store.Absolute(Path.Combine("library", "2023"))).Select(path => Path.GetFileName(path)).ToList();
        Assert.AreEqual("Holiday", folders.Single());
        Assert.AreEqual(StoredPaths.LibraryFile(2023, "Holiday", "a.jpg"), seeder.Item(id).StoredPath);
    }

    [TestMethod]
    public void Merging_MovesTheFilesAndDeletesTheSource()
    {
        using var store = new TestMediaStore();
        var seeder = new LibrarySeeder(store);
        var source = seeder.Collection(2023, "A");
        var target = seeder.Collection(2023, "B");
        var moved = seeder.AddItem(source, "x.jpg");
        seeder.AddItem(target, "x.jpg");

        store.Get<CollectionService>().Merge(source.Id, target.Id);

        Assert.AreEqual(0, store.Count("Collection", $"Id = {source.Id}"));
        Assert.AreEqual(target.Id, seeder.Item(moved).CollectionId);
        Assert.AreEqual(StoredPaths.LibraryFile(2023, "B", "x (2).jpg"), seeder.Item(moved).StoredPath);

        Assert.IsTrue(store.FileSystem.FileExists(store.Absolute(StoredPaths.LibraryFile(2023, "B", "x (2).jpg"))));
        Assert.IsFalse(store.FileSystem.DirectoryExists(store.Absolute(StoredPaths.LibraryFolder(2023, "A"))));
    }

    [TestMethod]
    public void Merging_AcrossYears_IsRejected()
    {
        using var store = new TestMediaStore();
        var collections = store.Get<CollectionService>();
        var a = collections.Create(2023, "A");
        var b = collections.Create(2022, "B");

        AssertEx.Throws<DomainValidationException>(() => collections.Merge(a.Id, b.Id));
    }

    [TestMethod]
    public void Deleting_IsOnlyAllowedWithoutLibraryItems()
    {
        using var store = new TestMediaStore();
        var seeder = new LibrarySeeder(store);
        var used = seeder.Collection(2023, "Used");
        seeder.AddItem(used, "a.jpg");
        var empty = seeder.Collection(2023, "Empty");

        AssertEx.Throws<DomainValidationException>(() => store.Get<CollectionService>().Delete(used.Id));
        store.Get<CollectionService>().Delete(empty.Id);

        Assert.AreEqual(1, store.Count("Collection"));
    }

    [TestMethod]
    public void CollectionsAreNotDeletedAutomatically()
    {
        using var store = new TestMediaStore();
        var seeder = new LibrarySeeder(store);
        var collection = seeder.Collection(2023, "A");
        var id = seeder.AddItem(collection, "a.jpg");

        store.Get<MarkIrrelevantService>().MarkIrrelevant([id]);

        Assert.AreEqual(1, store.Count("Collection"));
    }
}
