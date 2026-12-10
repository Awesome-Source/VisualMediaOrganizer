using VisualMediaOrganizer.Application.Library;
using VisualMediaOrganizer.Domain.Common;
using VisualMediaOrganizer.Domain.Tags;
using VisualMediaOrganizer.Infrastructure.Database.Repositories;
using VisualMediaOrganizer.Tests.TestSupport;

namespace VisualMediaOrganizer.Tests.Library;

[TestClass]
public sealed class LocationRulesTests
{
    [TestMethod]
    public void AnItemCanHaveSeveralLocations_AndCountsAreMaintained()
    {
        using var store = new TestMediaStore();
        var seeder = new LibrarySeeder(store);
        var collection = seeder.Collection(2023, "Rome");
        int[] ids = [seeder.AddItem(collection, "a.jpg"), seeder.AddItem(collection, "b.jpg")];
        var tagging = store.Get<MediaTaggingService>();
        Tag Location(string name) => store.Read(tx => store.Get<TagRepository>().GetByName(tx, TagKind.Location, name))!;

        tagging.Apply(TagKind.Location, new TagChangeRequest(ids, Add: ["Rome"]));
        tagging.Apply(TagKind.Location, new TagChangeRequest([ids[0]], Add: ["Vatican"]));

        Assert.AreEqual(2, Location("Rome").UsageCount);
        Assert.AreEqual(1, Location("Vatican").UsageCount);
        Assert.AreEqual(2, seeder.Item(ids[0]).LocationCount);
        Assert.AreEqual(1, seeder.Item(ids[1]).LocationCount);
        Assert.AreEqual(2, store.Count("MediaItem", "IsLocated = 1"));

        tagging.Apply(TagKind.Location, new TagChangeRequest(ids, Remove: [Location("Rome").Id]));
        Assert.AreEqual(0, Location("Rome").UsageCount);
        Assert.AreEqual(1, seeder.Item(ids[0]).LocationCount);
        Assert.AreEqual(1, store.Count("MediaItem", "IsLocated = 1"));
    }

    [TestMethod]
    public void NoLocation_RemovesTheLocationsAndIsClearedByAddingOne()
    {
        using var store = new TestMediaStore();
        var seeder = new LibrarySeeder(store);
        int[] ids = [seeder.AddItem(seeder.Collection(2023, "Rome"), "a.jpg")];
        var tagging = store.Get<MediaTaggingService>();

        tagging.Apply(TagKind.Location, new TagChangeRequest(ids, Add: ["Rome", "Vatican"]));
        tagging.Apply(TagKind.Location, new TagChangeRequest(ids, None: true));
        Assert.AreEqual(0, seeder.Item(ids[0]).LocationCount);
        Assert.IsTrue(seeder.Item(ids[0]).NoLocation);
        Assert.IsTrue(seeder.Item(ids[0]).IsLocated);
        Assert.AreEqual(0, store.Count("Location", "UsageCount > 0"));

        tagging.Apply(TagKind.Location, new TagChangeRequest(ids, Add: ["Rome"]));
        Assert.IsFalse(seeder.Item(ids[0]).NoLocation);
        Assert.AreEqual(1, seeder.Item(ids[0]).LocationCount);

        AssertEx.Throws<DomainValidationException>(() =>
            tagging.Apply(TagKind.Location, new TagChangeRequest(ids, Add: ["Milan"], None: true)));
    }
}
