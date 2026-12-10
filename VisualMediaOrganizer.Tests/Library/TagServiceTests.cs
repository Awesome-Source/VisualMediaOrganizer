using VisualMediaOrganizer.Application.Library;
using VisualMediaOrganizer.Application.Tags;
using VisualMediaOrganizer.Domain.Common;
using VisualMediaOrganizer.Domain.Tags;
using VisualMediaOrganizer.Infrastructure.Database.Repositories;
using VisualMediaOrganizer.Tests.TestSupport;

namespace VisualMediaOrganizer.Tests.Library;

[TestClass]
public sealed class TagServiceTests
{
    [TestMethod]
    public void RenamingToAnExistingName_ReportsTheExistingTag()
    {
        using var store = new TestMediaStore();
        var tags = store.Get<TagService>();
        var beach = tags.Create(TagKind.Label, "Beach");
        var sea = tags.Create(TagKind.Label, "Sea");

        var error = AssertEx.Throws<TagNameTakenException>(() => tags.Rename(TagKind.Label, sea.Id, "Beach"));

        Assert.AreEqual(beach.Id, error.ExistingTagId);
        Assert.AreEqual("beach", tags.Rename(TagKind.Label, beach.Id, "beach").Name);
    }

    [TestMethod]
    public void MergingLabels_UnitesTheItemsAndRecountsEverything()
    {
        using var store = new TestMediaStore();
        var seeder = new LibrarySeeder(store);
        var collection = seeder.Collection(2023, "C");
        var onlyA = seeder.AddItem(collection, "a.jpg");
        var both = seeder.AddItem(collection, "b.jpg");
        var tagging = store.Get<MediaTaggingService>();
        tagging.Apply(TagKind.Label, new TagChangeRequest([onlyA, both], Add: ["A"]));
        tagging.Apply(TagKind.Label, new TagChangeRequest([both], Add: ["B"]));
        var repository = store.Get<TagRepository>();
        var a = store.Read(tx => repository.GetByName(tx, TagKind.Label, "A"))!;
        var b = store.Read(tx => repository.GetByName(tx, TagKind.Label, "B"))!;

        store.Get<TagService>().Merge(TagKind.Label, a.Id, b.Id);

        Assert.IsNull(store.Read(tx => repository.GetById(tx, TagKind.Label, a.Id)));
        Assert.AreEqual(2, store.Read(tx => repository.GetById(tx, TagKind.Label, b.Id))!.UsageCount);
        Assert.AreEqual(1, seeder.Item(onlyA).LabelCount);
        Assert.AreEqual(1, seeder.Item(both).LabelCount);
    }

    [TestMethod]
    public void DeletingALabel_UpdatesTheItems()
    {
        using var store = new TestMediaStore();
        var seeder = new LibrarySeeder(store);
        var id = seeder.AddItem(seeder.Collection(2023, "C"), "a.jpg");
        store.Get<MediaTaggingService>().Apply(TagKind.Label, new TagChangeRequest([id], Add: ["Beach"]));
        var beach = store.Read(tx => store.Get<TagRepository>().GetByName(tx, TagKind.Label, "Beach"))!;

        store.Get<TagService>().Delete(TagKind.Label, beach.Id);

        Assert.AreEqual(0, seeder.Item(id).LabelCount);
        Assert.IsFalse(seeder.Item(id).IsLabeled);
    }

    [TestMethod]
    public void DeletingALocation_RemovesItFromTheItems()
    {
        using var store = new TestMediaStore();
        var seeder = new LibrarySeeder(store);
        var id = seeder.AddItem(seeder.Collection(2023, "C"), "a.jpg");
        store.Get<MediaTaggingService>().Apply(TagKind.Location, new TagChangeRequest([id], Add: ["Rome", "Vatican"]));
        var rome = store.Read(tx => store.Get<TagRepository>().GetByName(tx, TagKind.Location, "Rome"))!;

        store.Get<TagService>().Delete(TagKind.Location, rome.Id);

        Assert.AreEqual(1, seeder.Item(id).LocationCount);
        Assert.AreEqual(1, store.Count("MediaLocation"));
    }

    [TestMethod]
    public void MergingLocations_UnitesTheItemsAndRecountsEverything()
    {
        using var store = new TestMediaStore();
        var seeder = new LibrarySeeder(store);
        var id = seeder.AddItem(seeder.Collection(2023, "C"), "a.jpg");
        store.Get<MediaTaggingService>().Apply(TagKind.Location, new TagChangeRequest([id], Add: ["Rom", "Rome"]));
        var repository = store.Get<TagRepository>();
        var rom = store.Read(tx => repository.GetByName(tx, TagKind.Location, "Rom"))!;
        var rome = store.Read(tx => repository.GetByName(tx, TagKind.Location, "Rome"))!;

        store.Get<TagService>().Merge(TagKind.Location, rom.Id, rome.Id);

        Assert.IsNull(store.Read(tx => repository.GetById(tx, TagKind.Location, rom.Id)));
        Assert.AreEqual(1, store.Read(tx => repository.GetById(tx, TagKind.Location, rome.Id))!.UsageCount);
        Assert.AreEqual(1, seeder.Item(id).LocationCount);
    }
}
