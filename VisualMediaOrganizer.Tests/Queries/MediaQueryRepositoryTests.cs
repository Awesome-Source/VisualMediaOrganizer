using VisualMediaOrganizer.Application.Library;
using VisualMediaOrganizer.Domain.Collections;
using VisualMediaOrganizer.Domain.Common;
using VisualMediaOrganizer.Domain.Tags;
using VisualMediaOrganizer.Infrastructure.Database.Queries;
using VisualMediaOrganizer.Infrastructure.Database.Queries.Media;
using VisualMediaOrganizer.Tests.TestSupport;

namespace VisualMediaOrganizer.Tests.Queries;

[TestClass]
public sealed class MediaQueryRepositoryTests
{
    private const int ItemCount = 120;
    private const int PageSize = 50;

    private TestMediaStore _store = null!;
    private MediaQueryRepository _queries = null!;
    private Collection _collection = null!;

    /// <summary>Item i is named f{i:000}.jpg; timestamps repeat every 30 items, so the Id tiebreaker matters.</summary>
    private readonly List<(int Id, string Name, DateTime Timestamp)> _items = [];

    [TestInitialize]
    public void Initialize()
    {
        _store = new TestMediaStore();
        _queries = _store.Get<MediaQueryRepository>();
        var seeder = new LibrarySeeder(_store);
        _collection = seeder.Collection(2023, "C");
        for (var i = 0; i < ItemCount; i++)
        {
            var name = $"f{i:000}.jpg";
            var timestamp = TestFiles.Utc(2023).AddMinutes(i % 30);
            _items.Add((seeder.AddItem(_collection, name, timestamp), name, timestamp));
        }
    }

    [TestCleanup]
    public void Cleanup()
    {
        _store.Dispose();
    }

    private List<int> ReadAllPages(MediaFilter filter, ListSort sort, Action<int>? afterPage = null)
    {
        var ids = new List<int>();
        KeysetPosition? cursor = null;
        var pageNumber = 0;
        do
        {
            var after = cursor;
            var page = _store.Read(tx => _queries.Page(tx, filter, sort, after, PageSize));
            ids.AddRange(page.Items.Select(i => i.Id));
            cursor = page.Next;
            afterPage?.Invoke(++pageNumber);
        }
        while (cursor != null);

        return ids;
    }

    [TestMethod]
    public void PagingByTimestamp_ReturnsEveryItemOnceInTotalOrder()
    {
        var expected = _items.OrderBy(i => i.Timestamp).ThenBy(i => i.Id).Select(i => i.Id).ToList();

        var ids = ReadAllPages(new MediaFilter(), ListSort.Default);

        CollectionAssert.AreEqual(expected, ids);
        CollectionAssert.AreEqual(expected, _store.Read(tx => _queries.Ids(tx, new MediaFilter(), ListSort.Default)));
        Assert.AreEqual(ItemCount, _store.Read(tx => _queries.Page(tx, new MediaFilter(), ListSort.Default, null, PageSize)).TotalCount);
    }

    [TestMethod]
    public void PagingByNameDescending_ReturnsEveryItemOnceInTotalOrder()
    {
        var sort = new ListSort(SortField.Name, SortDirection.Desc);
        var expected = _items.OrderByDescending(i => i.Name, StringComparer.Ordinal).Select(i => i.Id).ToList();

        CollectionAssert.AreEqual(expected, ReadAllPages(new MediaFilter(), sort));
    }

    [TestMethod]
    public void ItemsLeavingTheFilterBetweenPages_DoNotCauseSkips()
    {
        var filter = new MediaFilter { Labeled = false };
        var sort = new ListSort(SortField.Name, SortDirection.Asc);
        var firstPage = _store.Read(tx => _queries.Page(tx, filter, sort, null, PageSize));

        // Label the items just shown, as the user would while working through "Missing labels".
        _store.Get<MediaTaggingService>().Apply(TagKind.Label, new TagChangeRequest(firstPage.Items.Select(i => i.Id).ToList(), Add: ["Beach"]));

        var rest = new List<int>();
        var cursor = firstPage.Next;
        while (cursor != null)
        {
            var after = cursor;
            var page = _store.Read(tx => _queries.Page(tx, filter, sort, after, PageSize));
            rest.AddRange(page.Items.Select(i => i.Id));
            cursor = page.Next;
        }

        Assert.AreEqual(ItemCount - PageSize, rest.Count);
        Assert.AreEqual(0, rest.Intersect(firstPage.Items.Select(i => i.Id)).Count());
    }

    [TestMethod]
    public void Neighbors_WorkForAnItemThatNoLongerMatchesTheFilter()
    {
        var filter = new MediaFilter { Labeled = false };
        var sort = new ListSort(SortField.Name, SortDirection.Asc);
        var byName = _items.OrderBy(i => i.Name, StringComparer.Ordinal).Select(i => i.Id).ToList();
        var current = byName[60];
        _store.Get<MediaTaggingService>().Apply(TagKind.Label, new TagChangeRequest([current], Add: ["Beach"]));

        var neighbors = _store.Read(tx => _queries.Neighbors(tx, filter, sort, current));

        Assert.AreEqual(byName[59], neighbors.PreviousId);
        Assert.AreEqual(byName[61], neighbors.NextId);
    }

    [TestMethod]
    public void Neighbors_AtTheEnds_AreNull()
    {
        var byName = _items.OrderBy(i => i.Name, StringComparer.Ordinal).Select(i => i.Id).ToList();
        var sort = new ListSort(SortField.Name, SortDirection.Asc);

        Assert.IsNull(_store.Read(tx => _queries.Neighbors(tx, new MediaFilter(), sort, byName[0])).PreviousId);
        Assert.IsNull(_store.Read(tx => _queries.Neighbors(tx, new MediaFilter(), sort, byName[^1])).NextId);
    }

    [TestMethod]
    public void IdsRange_SpansPagesAndAcceptsEitherOrder()
    {
        var sort = new ListSort(SortField.Timestamp, SortDirection.Desc);
        var expected = _items.OrderByDescending(i => i.Timestamp).ThenByDescending(i => i.Id).Select(i => i.Id).ToList();

        var range = _store.Read(tx => _queries.IdsRange(tx, new MediaFilter(), sort, expected[90], expected[40]));

        CollectionAssert.AreEqual(expected.Skip(40).Take(51).ToList(), range);
    }

    [TestMethod]
    public void FileNameSearch_MatchesNonAsciiCaseInsensitively()
    {
        var seeder = new LibrarySeeder(_store);
        var umlaut = seeder.AddItem(_collection, "Ölberg_100%.jpg");

        var byUmlaut = _store.Read(tx => _queries.Ids(tx, new MediaFilter { Query = "öl" }, ListSort.Default));
        var byWildcard = _store.Read(tx => _queries.Ids(tx, new MediaFilter { Query = "%" }, ListSort.Default));

        CollectionAssert.AreEqual(new[] { umlaut }, byUmlaut);
        CollectionAssert.AreEqual(new[] { umlaut }, byWildcard, "LIKE wildcards in the query are matched literally.");
    }

    [TestMethod]
    public void UnknownItems_AreReportedForRangesAndNeighbors()
    {
        AssertEx.Throws<NotFoundException>(() => _store.Read(tx => _queries.Neighbors(tx, new MediaFilter(), ListSort.Default, 99999)));
        AssertEx.Throws<NotFoundException>(() => _store.Read(tx => _queries.IdsRange(tx, new MediaFilter(), ListSort.Default, _items[0].Id, 99999)));
    }

    [TestMethod]
    public void SelectionSummary_ReportsTagsOnAllAndSomeItems()
    {
        var ids = _items.Take(3).Select(i => i.Id).ToList();
        _store.Get<MediaTaggingService>().Apply(TagKind.Label, new TagChangeRequest(ids, Add: ["Beach"]));
        _store.Get<MediaTaggingService>().Apply(TagKind.Label, new TagChangeRequest([ids[0]], Add: ["Sea"]));
        _store.Get<MediaTaggingService>().Apply(TagKind.Location, new TagChangeRequest([ids[1], ids[2]], None: true));

        var summary = _store.Get<SelectionSummaryService>().Summarize(ids);

        Assert.AreEqual(3, summary.ItemCount);
        CollectionAssert.AreEqual(new[] { 2023 }, summary.Years.ToArray());
        Assert.AreEqual(3, summary.Labels.Single(l => l.Name == "Beach").ItemCount);
        Assert.AreEqual(1, summary.Labels.Single(l => l.Name == "Sea").ItemCount);
        Assert.AreEqual(0, summary.ItemsWithNoLabel);
        Assert.AreEqual(2, summary.ItemsWithNoLocation);
        Assert.AreEqual(0, summary.ItemsWithNoPerson);
        Assert.AreEqual(0, _store.Count("Selection"));
    }

    [TestMethod]
    public void Lookup_DropsItemsThatLeftTheFilter_AndKeepsTheSortOrder()
    {
        var labeled = _items.Take(3).Select(i => i.Id).ToList();
        _store.Get<MediaTaggingService>().Apply(TagKind.Label, new TagChangeRequest(labeled, Add: ["Beach"]));
        var requested = _items.Take(6).Select(i => i.Id).Reverse().ToList();
        var sort = new ListSort(SortField.Name, SortDirection.Asc);

        var result = _store.Read(tx => _queries.Lookup(tx, new MediaFilter { Labeled = false }, sort, requested));

        CollectionAssert.AreEqual(_items.Skip(3).Take(3).Select(i => i.Id).ToList(), result.Items.Select(i => i.Id).ToList());
        Assert.AreEqual(ItemCount - 3, result.TotalCount);
    }
}
