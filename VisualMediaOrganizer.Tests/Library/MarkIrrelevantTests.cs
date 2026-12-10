using VisualMediaOrganizer.Application.Library;
using VisualMediaOrganizer.Domain.Paths;
using VisualMediaOrganizer.Domain.Tags;
using VisualMediaOrganizer.Infrastructure.Database.Repositories;
using VisualMediaOrganizer.Tests.TestSupport;

namespace VisualMediaOrganizer.Tests.Library;

[TestClass]
public sealed class MarkIrrelevantTests
{
    [TestMethod]
    public void MarkingIrrelevant_MovesTheItemToTheTrashAndRemovesItsTags()
    {
        using var store = new TestMediaStore();
        var seeder = new LibrarySeeder(store);
        var collection = seeder.Collection(2023, "Holiday Italy");
        int[] ids = [seeder.AddItem(collection, "a.jpg"), seeder.AddItem(collection, "b.jpg")];
        store.Get<MediaTaggingService>().Apply(TagKind.Label, new TagChangeRequest(ids, Add: ["Beach"]));
        store.Get<MediaTaggingService>().Apply(TagKind.Location, new TagChangeRequest(ids, Add: ["Rome"]));
        store.Get<MediaTaggingService>().Apply(TagKind.Person, new TagChangeRequest(ids, None: true));
        var libraryPath = seeder.Item(ids[0]).StoredPath;

        store.Get<MarkIrrelevantService>().MarkIrrelevant([ids[0]]);

        Assert.IsNull(seeder.FindItem(ids[0]));
        var irrelevant = store.IrrelevantItems().Single();
        var trashPath = StoredPaths.TrashFile(2023, "Holiday Italy", "a.jpg");
        Assert.AreEqual(trashPath, irrelevant.StoredPath);
        Assert.IsFalse(store.FileSystem.FileExists(store.Absolute(libraryPath)));
        Assert.IsTrue(store.FileSystem.FileExists(store.Absolute(trashPath)));

        var tags = store.Get<TagRepository>();
        Assert.AreEqual(1, store.Read(tx => tags.GetByName(tx, TagKind.Label, "Beach"))!.UsageCount);
        Assert.AreEqual(1, store.Read(tx => tags.GetByName(tx, TagKind.Location, "Rome"))!.UsageCount);
        Assert.AreEqual(1, store.Count("MediaItem", "NoPerson = 1"));
        Assert.AreEqual(1, store.Count("MediaLabel"));
        Assert.AreEqual(1, store.Count("MediaLocation"));
    }

    [TestMethod]
    public void TrashNameCollision_GetsASuffix()
    {
        using var store = new TestMediaStore();
        var seeder = new LibrarySeeder(store);
        var first = seeder.AddItem(seeder.Collection(2023, "X"), "a.jpg");
        store.Get<MarkIrrelevantService>().MarkIrrelevant([first]);

        var second = seeder.AddItem(store.Read(tx => store.Get<CollectionRepository>().GetByYearAndNormalizedName(tx, 2023, "X"))!, "a (copy).jpg");
        store.Write(tx => tx.ExecuteNonQuery(
            "UPDATE MediaItem SET FileName = 'a.jpg' WHERE Id = @Id",
            new Dictionary<string, object?> { ["@Id"] = second }));
        store.Get<MarkIrrelevantService>().MarkIrrelevant([second]);

        var paths = store.IrrelevantItems().Select(i => i.StoredPath).ToList();
        CollectionAssert.AreEquivalent(
            new[] { StoredPaths.TrashFile(2023, "X", "a.jpg"), StoredPaths.TrashFile(2023, "X", "a (2).jpg") },
            paths);
    }

    [TestMethod]
    public void AMovedItem_GoesToTheTrashFolderOfItsNewCollection()
    {
        using var store = new TestMediaStore();
        var seeder = new LibrarySeeder(store);
        var source = seeder.Collection(2023, "A");
        var target = seeder.Collection(2023, "B");
        var id = seeder.AddItem(source, "a.jpg");
        store.Get<AssignCollectionService>().Assign([id], target.Id, null);

        store.Get<MarkIrrelevantService>().MarkIrrelevant([id]);

        Assert.AreEqual(StoredPaths.TrashFile(2023, "B", "a.jpg"), store.IrrelevantItems().Single().StoredPath);
        Assert.IsTrue(store.FileSystem.FileExists(store.Absolute(StoredPaths.TrashFile(2023, "B", "a.jpg"))));
        Assert.IsFalse(store.FileSystem.DirectoryExists(store.Absolute(StoredPaths.LibraryFolder(2023, "A"))));
        Assert.IsFalse(store.FileSystem.DirectoryExists(store.Absolute(StoredPaths.LibraryFolder(2023, "B"))));
    }
}
