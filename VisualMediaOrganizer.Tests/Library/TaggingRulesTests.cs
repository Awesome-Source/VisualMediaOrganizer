using VisualMediaOrganizer.Application.Library;
using VisualMediaOrganizer.Domain.Common;
using VisualMediaOrganizer.Domain.Tags;
using VisualMediaOrganizer.Infrastructure.Database.Repositories;
using VisualMediaOrganizer.Tests.TestSupport;

namespace VisualMediaOrganizer.Tests.Library;

[TestClass]
public sealed class TaggingRulesTests
{
    private TestMediaStore _store = null!;
    private LibrarySeeder _seeder = null!;
    private int[] _ids = null!;

    [TestInitialize]
    public void Initialize()
    {
        _store = new TestMediaStore();
        _seeder = new LibrarySeeder(_store);
        var collection = _seeder.Collection(2023, "Holiday Italy");
        _ids = [_seeder.AddItem(collection, "a.jpg"), _seeder.AddItem(collection, "b.jpg")];
    }

    [TestCleanup]
    public void Cleanup()
    {
        _store.Dispose();
    }

    private MediaTaggingService Tagging => _store.Get<MediaTaggingService>();

    private Tag Label(string name) => _store.Read(tx => _store.Get<TagRepository>().GetByName(tx, TagKind.Label, name))!;

    private List<int> LabelIdsOf(int itemId) => _store.Read(tx => tx.ExecuteQuery(
        "SELECT TagId FROM MediaLabel WHERE MediaItemId = @Id ORDER BY TagId",
        r => r.GetInt("TagId"),
        new Dictionary<string, object?> { ["@Id"] = itemId }));

    [TestMethod]
    public void AddingALabel_CreatesItAndMaintainsCounts()
    {
        Tagging.Apply(TagKind.Label, new TagChangeRequest(_ids, Add: ["Beach"]));

        var beach = Label("Beach");
        Assert.AreEqual(2, beach.UsageCount);
        Assert.IsNotNull(beach.LastUsedUtc);
        Assert.IsTrue(_ids.All(id => _seeder.Item(id).LabelCount == 1));
        Assert.AreEqual(2, _store.Count("MediaItem", "IsLabeled = 1"));
    }

    [TestMethod]
    public void AddingTheSameLabelTwice_AppliesItOnce()
    {
        Tagging.Apply(TagKind.Label, new TagChangeRequest(_ids, Add: ["Beach"]));
        Tagging.Apply(TagKind.Label, new TagChangeRequest(_ids, Add: ["Beach"]));

        Assert.AreEqual(2, Label("Beach").UsageCount);
        Assert.AreEqual(1, _seeder.Item(_ids[0]).LabelCount);
    }

    [TestMethod]
    public void LabelNames_AreCaseSensitive()
    {
        Tagging.Apply(TagKind.Label, new TagChangeRequest([_ids[0]], Add: ["Beach", "beach"]));
        Assert.AreEqual(2, _seeder.Item(_ids[0]).LabelCount);
    }

    [TestMethod]
    public void NoLabel_RemovesAllLabelsAndSetsTheFlag()
    {
        Tagging.Apply(TagKind.Label, new TagChangeRequest(_ids, Add: ["Beach", "Sea"]));
        Tagging.Apply(TagKind.Label, new TagChangeRequest(_ids, None: true));

        Assert.AreEqual(0, LabelIdsOf(_ids[0]).Count);
        Assert.AreEqual(0, Label("Beach").UsageCount);
        Assert.AreEqual(0, _seeder.Item(_ids[1]).LabelCount);
        Assert.IsTrue(_seeder.Item(_ids[1]).NoLabel);
        Assert.IsTrue(_seeder.Item(_ids[1]).IsLabeled);
        Assert.AreEqual(2, _store.Count("MediaItem", "IsLabeled = 1"));
    }

    [TestMethod]
    public void AddingALabel_ClearsNoLabel()
    {
        Tagging.Apply(TagKind.Label, new TagChangeRequest(_ids, None: true));
        Tagging.Apply(TagKind.Label, new TagChangeRequest(_ids, Add: ["Beach"]));

        CollectionAssert.AreEqual(new[] { Label("Beach").Id }, LabelIdsOf(_ids[0]));
        Assert.AreEqual(0, _store.Count("MediaItem", "NoLabel = 1"));
    }

    [TestMethod]
    public void ClearingNoLabel_LeavesTheItemsUnlabeled()
    {
        Tagging.Apply(TagKind.Label, new TagChangeRequest(_ids, None: true));
        Tagging.Apply(TagKind.Label, new TagChangeRequest([_ids[0]], None: false));

        Assert.IsFalse(_seeder.Item(_ids[0]).NoLabel);
        Assert.IsFalse(_seeder.Item(_ids[0]).IsLabeled);
        Assert.IsTrue(_seeder.Item(_ids[1]).NoLabel);
    }

    [TestMethod]
    public void NoneCombinedWithOtherLabels_IsRejected()
    {
        AssertEx.Throws<DomainValidationException>(() =>
            Tagging.Apply(TagKind.Label, new TagChangeRequest(_ids, Add: ["Beach"], None: true)));
        Assert.AreEqual(0, _store.Count("MediaLabel"));
        Assert.AreEqual(0, _store.Count("MediaItem", "NoLabel = 1"));
    }

    [TestMethod]
    public void RemovingALabel_DecrementsTheUsageCount()
    {
        Tagging.Apply(TagKind.Label, new TagChangeRequest(_ids, Add: ["Beach"]));
        Tagging.Apply(TagKind.Label, new TagChangeRequest([_ids[0]], Remove: [Label("Beach").Id]));

        Assert.AreEqual(1, Label("Beach").UsageCount);
        Assert.AreEqual(0, _seeder.Item(_ids[0]).LabelCount);
        Assert.IsFalse(_seeder.Item(_ids[0]).IsLabeled);
    }

    [TestMethod]
    public void NoPerson_IsExclusiveLikeNoLabel()
    {
        Tagging.Apply(TagKind.Person, new TagChangeRequest(_ids, Add: ["Anna"]));
        Tagging.Apply(TagKind.Person, new TagChangeRequest(_ids, None: true));
        Assert.AreEqual(2, _store.Count("MediaItem", "NoPerson = 1"));
        Assert.AreEqual(0, _store.Count("MediaPerson"));

        Tagging.Apply(TagKind.Person, new TagChangeRequest([_ids[0]], Add: ["Ben"]));
        Assert.AreEqual(1, _store.Count("MediaItem", "NoPerson = 1"));
        Assert.AreEqual(1, _seeder.Item(_ids[0]).PersonCount);
        Assert.IsFalse(_seeder.Item(_ids[0]).NoPerson);
    }

    [TestMethod]
    public void AllThreeTagKinds_MakeItemsFullyProcessed()
    {
        Tagging.Apply(TagKind.Label, new TagChangeRequest(_ids, Add: ["Beach"]));
        Tagging.Apply(TagKind.Location, new TagChangeRequest(_ids, None: true));
        Assert.AreEqual(0, _store.Count("MediaItem", "IsFullyProcessed = 1"));

        Tagging.Apply(TagKind.Person, new TagChangeRequest(_ids, None: true));

        Assert.AreEqual(2, _store.Count("MediaItem", "IsFullyProcessed = 1"));
        Assert.IsTrue(_seeder.Item(_ids[0]).IsFullyProcessed);
    }

    [TestMethod]
    public void UnknownItemIds_RejectTheWholeAction()
    {
        var error = AssertEx.Throws<NotFoundException>(() =>
            Tagging.Apply(TagKind.Label, new TagChangeRequest([_ids[0], 9999], Add: ["Beach"])));

        CollectionAssert.AreEqual(new[] { 9999 }, error.MissingIds.ToArray());
        Assert.AreEqual(0, _store.Count("Label", "Name = 'Beach'"));
        Assert.AreEqual(0, _store.Count("Selection"));
    }
}
