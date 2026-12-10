using VisualMediaOrganizer.Application.Library;
using VisualMediaOrganizer.Domain.Common;
using VisualMediaOrganizer.Domain.Paths;
using VisualMediaOrganizer.Tests.TestSupport;

namespace VisualMediaOrganizer.Tests.Library;

[TestClass]
public sealed class FileTimestampRuleTests
{
    [TestMethod]
    public void SameYear_OnlyChangesTheDate()
    {
        using var store = new TestMediaStore();
        var seeder = new LibrarySeeder(store);
        var collection = seeder.Collection(2023, "A");
        var id = seeder.AddItem(collection, "a.jpg");
        var newTimestamp = TestFiles.Utc(2023, 12, 24);

        var result = store.Get<FileTimestampService>().Change(id, new FileTimestampChange(newTimestamp));

        var item = seeder.Item(id);
        Assert.IsFalse(result.Moved);
        Assert.AreEqual(newTimestamp, item.File.FileTimestampUtc);
        Assert.AreEqual(2023, item.File.Year);
        Assert.AreEqual(collection.Id, item.CollectionId);
        Assert.IsTrue(store.FileSystem.FileExists(store.Absolute(item.StoredPath)));
    }

    [TestMethod]
    public void OtherYearWithoutCollection_IsRejected()
    {
        using var store = new TestMediaStore();
        var seeder = new LibrarySeeder(store);
        var id = seeder.AddItem(seeder.Collection(2023, "A"), "a.jpg");
        var before = seeder.Item(id);

        AssertEx.Throws<DomainValidationException>(() =>
            store.Get<FileTimestampService>().Change(id, new FileTimestampChange(TestFiles.Utc(2022))));

        var after = seeder.Item(id);
        Assert.AreEqual(before.File.FileTimestampUtc, after.File.FileTimestampUtc);
        Assert.AreEqual(2023, after.File.Year);
    }

    [TestMethod]
    public void OtherYearWithCollectionOfAnotherYear_IsRejected()
    {
        using var store = new TestMediaStore();
        var seeder = new LibrarySeeder(store);
        var collection = seeder.Collection(2023, "A");
        var id = seeder.AddItem(collection, "a.jpg");

        AssertEx.Throws<DomainValidationException>(() =>
            store.Get<FileTimestampService>().Change(id, new FileTimestampChange(TestFiles.Utc(2022), CollectionId: collection.Id)));
        Assert.AreEqual(2023, seeder.Item(id).File.Year);
    }

    [TestMethod]
    public void OtherYearWithNewCollection_SavesEverythingTogetherAndMovesTheFile()
    {
        using var store = new TestMediaStore();
        var seeder = new LibrarySeeder(store);
        var id = seeder.AddItem(seeder.Collection(2023, "A"), "a.jpg");
        var newTimestamp = TestFiles.Utc(2022, 5, 5);

        var result = store.Get<FileTimestampService>().Change(id, new FileTimestampChange(newTimestamp, NewCollectionName: "Spring"));

        var item = seeder.Item(id);
        Assert.IsTrue(result.Moved);
        Assert.AreEqual(2022, item.File.Year);
        Assert.AreEqual(newTimestamp, item.File.FileTimestampUtc);
        Assert.AreEqual(result.CollectionId, item.CollectionId);
        Assert.AreEqual(StoredPaths.LibraryFile(2022, "Spring", "a.jpg"), item.StoredPath);
        Assert.IsTrue(store.FileSystem.FileExists(store.Absolute(item.StoredPath)));
    }
}
