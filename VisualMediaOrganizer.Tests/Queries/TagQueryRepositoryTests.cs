using VisualMediaOrganizer.Application.Library;
using VisualMediaOrganizer.Application.Tags;
using VisualMediaOrganizer.Domain.Tags;
using VisualMediaOrganizer.Infrastructure.Database.Queries;
using VisualMediaOrganizer.Tests.TestSupport;

namespace VisualMediaOrganizer.Tests.Queries;

[TestClass]
public sealed class TagQueryRepositoryTests
{
    [TestMethod]
    public void RecentAndAutocomplete_PreferPrefixMatches()
    {
        using var store = new TestMediaStore();
        var seeder = new LibrarySeeder(store);
        var id = seeder.AddItem(seeder.Collection(2023, "C"), "a.jpg");
        var tags = store.Get<TagService>();
        tags.Create(TagKind.Label, "Seaside beach");
        tags.Create(TagKind.Label, "Beach");
        store.Get<MediaTaggingService>().Apply(TagKind.Label, new TagChangeRequest([id], Add: ["Beach"]));
        var queries = store.Get<TagQueryRepository>();

        var recent = store.Read(tx => queries.Recent(tx, TagKind.Label));
        CollectionAssert.AreEqual(new[] { "Beach" }, recent.Select(t => t.Name).ToArray());

        var suggestions = store.Read(tx => queries.Autocomplete(tx, TagKind.Label, "bea"));
        CollectionAssert.AreEqual(new[] { "Beach", "Seaside beach" }, suggestions.Select(t => t.Name).ToArray());
        Assert.AreEqual(0, store.Read(tx => queries.Autocomplete(tx, TagKind.Label, "  ")).Count);
    }

    [TestMethod]
    public void ManagementList_IsSortedByName_AndPages()
    {
        using var store = new TestMediaStore();
        var tags = store.Get<TagService>();
        foreach (var name in new[] { "Anna", "Ben", "Clara" })
        {
            tags.Create(TagKind.Person, name);
        }

        var queries = store.Get<TagQueryRepository>();
        var firstPage = store.Read(tx => queries.List(tx, TagKind.Person, null, 1, 2));
        var secondPage = store.Read(tx => queries.List(tx, TagKind.Person, null, 2, 2));
        var filtered = store.Read(tx => queries.List(tx, TagKind.Person, "an", 1, 10));

        Assert.AreEqual(3, firstPage.TotalCount);
        CollectionAssert.AreEqual(new[] { "Anna", "Ben" }, firstPage.Items.Select(t => t.Name).ToArray());
        CollectionAssert.AreEqual(new[] { "Clara" }, secondPage.Items.Select(t => t.Name).ToArray());
        CollectionAssert.AreEqual(new[] { "Anna" }, filtered.Items.Select(t => t.Name).ToArray());
    }
}
