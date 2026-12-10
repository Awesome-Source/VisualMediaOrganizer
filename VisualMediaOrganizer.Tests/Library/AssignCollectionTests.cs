using VisualMediaOrganizer.Application.Library;
using VisualMediaOrganizer.Domain.Common;
using VisualMediaOrganizer.Domain.Paths;
using VisualMediaOrganizer.Domain.Store;
using VisualMediaOrganizer.Infrastructure.Store;
using VisualMediaOrganizer.Tests.TestSupport;

namespace VisualMediaOrganizer.Tests.Library;

[TestClass]
public sealed class AssignCollectionTests
{
    [TestMethod]
    public void AssigningACollection_UpdatesTheDbAndMovesTheFileInTheSameAction()
    {
        using var store = new TestMediaStore();
        var seeder = new LibrarySeeder(store);
        var source = seeder.Collection(2023, "A");
        var target = seeder.Collection(2023, "B");
        var id = seeder.AddItem(source, "a.jpg");

        store.Get<AssignCollectionService>().Assign([id], target.Id, null);

        var item = seeder.Item(id);
        var newPath = StoredPaths.LibraryFile(2023, "B", "a.jpg");
        Assert.AreEqual(target.Id, item.CollectionId);
        Assert.AreEqual(newPath, item.StoredPath);
        Assert.IsTrue(store.FileSystem.FileExists(store.Absolute(newPath)));
        Assert.IsFalse(store.FileSystem.DirectoryExists(store.Absolute(StoredPaths.LibraryFolder(2023, "A"))));
        Assert.IsFalse(store.Get<StoreMoveJournal>().Exists);
    }

    [TestMethod]
    public void AFailingMove_UndoesTheOtherMovesAndChangesNothingInTheDb()
    {
        using var store = new TestMediaStore();
        var seeder = new LibrarySeeder(store);
        var source = seeder.Collection(2023, "A");
        var target = seeder.Collection(2023, "B");
        var first = seeder.AddItem(source, "a.jpg");
        var second = seeder.AddItem(source, "b.jpg");
        store.FileSystem.Lock(store.Absolute(seeder.Item(second).StoredPath));

        var error = AssertEx.Throws<StoreMoveFailedException>(() =>
            store.Get<AssignCollectionService>().Assign([first, second], target.Id, null));

        StringAssert.Contains(error.Message, "b.jpg");
        Assert.AreEqual(source.Id, seeder.Item(first).CollectionId);
        Assert.AreEqual(source.Id, seeder.Item(second).CollectionId);
        Assert.IsTrue(store.FileSystem.FileExists(store.Absolute(StoredPaths.LibraryFile(2023, "A", "a.jpg"))));
        Assert.IsFalse(store.FileSystem.DirectoryExists(store.Absolute(StoredPaths.LibraryFolder(2023, "B"))));
        Assert.IsFalse(store.Get<StoreMoveJournal>().Exists);
    }

    [TestMethod]
    public void ItemsOfAnotherYear_RejectTheWholeAction()
    {
        using var store = new TestMediaStore();
        var seeder = new LibrarySeeder(store);
        var a2023 = seeder.Collection(2023, "A");
        var b2023 = seeder.Collection(2023, "B");
        var c2022 = seeder.Collection(2022, "C");
        var ok = seeder.AddItem(a2023, "a.jpg");
        var wrongYear = seeder.AddItem(c2022, "c.jpg");

        var error = AssertEx.Throws<DomainValidationException>(() =>
            store.Get<AssignCollectionService>().Assign([ok, wrongYear], b2023.Id, null));

        CollectionAssert.AreEqual(new[] { wrongYear }, error.OffendingIds.ToArray());
        Assert.AreEqual(a2023.Id, seeder.Item(ok).CollectionId);
        Assert.IsTrue(store.FileSystem.FileExists(store.Absolute(seeder.Item(ok).StoredPath)));
    }

    [TestMethod]
    public void NewCollectionName_ForSeveralYears_IsRejected()
    {
        using var store = new TestMediaStore();
        var seeder = new LibrarySeeder(store);
        var a = seeder.AddItem(seeder.Collection(2023, "A"), "a.jpg");
        var b = seeder.AddItem(seeder.Collection(2022, "B"), "b.jpg");

        AssertEx.Throws<DomainValidationException>(() =>
            store.Get<AssignCollectionService>().Assign([a, b], null, "New"));
        Assert.AreEqual(0, store.Count("Collection", "Name = 'New'"));
    }

    [TestMethod]
    public void NameCollisionInTheTargetFolder_GetsASuffix()
    {
        using var store = new TestMediaStore();
        var seeder = new LibrarySeeder(store);
        var source = seeder.Collection(2023, "A");
        var target = seeder.Collection(2023, "B");
        seeder.AddItem(target, "a.jpg");
        var moving = seeder.AddItem(source, "A.JPG");

        store.Get<AssignCollectionService>().Assign([moving], target.Id, null);

        Assert.AreEqual(StoredPaths.LibraryFile(2023, "B", "A (2).JPG"), seeder.Item(moving).StoredPath);
    }

    [TestMethod]
    public void NewCollectionNameDifferingOnlyInCase_IsRejectedNamingTheExistingCollection()
    {
        using var store = new TestMediaStore();
        var seeder = new LibrarySeeder(store);
        seeder.Collection(2023, "Holiday Italy");
        var id = seeder.AddItem(seeder.Collection(2023, "A"), "a.jpg");

        var error = AssertEx.Throws<DomainValidationException>(() =>
            store.Get<AssignCollectionService>().Assign([id], null, "holiday italy"));

        Assert.AreEqual("A collection 'Holiday Italy' already exists in 2023.", error.Message);
    }

    [TestMethod]
    public void NewCollectionNameMatchingExactly_UsesTheExistingCollection()
    {
        using var store = new TestMediaStore();
        var seeder = new LibrarySeeder(store);
        var existing = seeder.Collection(2023, "Holiday Italy");
        var id = seeder.AddItem(seeder.Collection(2023, "A"), "a.jpg");

        var result = store.Get<AssignCollectionService>().Assign([id], null, "Holiday Italy");

        Assert.AreEqual(existing.Id, result.CollectionId);
        Assert.AreEqual(1, store.Count("Collection", "Name = 'Holiday Italy'"));
    }
}
