using Apollo.Core.Interfaces;
using VisualMediaOrganizer.Domain.Common;
using VisualMediaOrganizer.Domain.Media;
using VisualMediaOrganizer.Domain.Staging;
using VisualMediaOrganizer.Infrastructure.Database.Repositories;

namespace VisualMediaOrganizer.Infrastructure.Database.Queries.Staging;

/// <summary>Read-side queries of the pending import: grid, ids, ranges, detail, warnings, collections tree and counts.</summary>
public sealed class StagedQueryRepository
{
    private const string ListColumns =
        "s.Id, s.Sha256, s.FileName, s.MediaType, s.Extension, s.FileSize, s.FileTimestampUtcTicks, s.Year, s.Orientation, s.Kind, s.Decision, " +
        "s.CollectionId, (SELECT c.Name FROM Collection c WHERE c.Id = s.CollectionId) AS CollectionName, " +
        "s.DetectedYear, s.DetectedCollectionName, s.HasYearConflict, s.IsBrowserUnsupported, s.ImportError, " +
        "EXISTS (SELECT 1 FROM StagedWarning w WHERE w.StagedItemId = s.Id) AS HasWarning";

    public KeysetResult<StagedListItem> Page(IWithinTransactionExecutor tx, StagedItemFilter filter, ListSort sort, KeysetPosition? after, int pageSize)
    {
        return Builder(filter, sort).Page(tx, ListColumns, MapListItem, after, pageSize);
    }

    public List<int> Ids(IWithinTransactionExecutor tx, StagedItemFilter filter, ListSort sort)
    {
        return Builder(filter, sort).Ids(tx);
    }

    public List<int> IdsRange(IWithinTransactionExecutor tx, StagedItemFilter filter, ListSort sort, int fromId, int toId)
    {
        var builder = Builder(filter, sort);
        var from = builder.PositionOf(tx, fromId) ?? throw new NotFoundException($"The staged item {fromId} does not exist.");
        var to = builder.PositionOf(tx, toId) ?? throw new NotFoundException($"The staged item {toId} does not exist.");
        return builder.IdsBetween(tx, from, to);
    }

    /// <summary>Previous/next item of the viewer, computed from the item's sort key (works if it no longer matches).</summary>
    public NeighborIds Neighbors(IWithinTransactionExecutor tx, StagedItemFilter filter, ListSort sort, int id)
    {
        var builder = Builder(filter, sort);
        var position = builder.PositionOf(tx, id) ?? throw new NotFoundException($"The staged item {id} does not exist.");
        return new NeighborIds(builder.Neighbor(tx, position, next: false), builder.Neighbor(tx, position, next: true));
    }

    /// <summary>The given items that still match the filter (in sort order) and the filter's total count, to refresh a grid after an action.</summary>
    public LookupResult<StagedListItem> Lookup(IWithinTransactionExecutor tx, StagedItemFilter filter, ListSort sort, IReadOnlyCollection<int> ids)
    {
        var restricted = new KeysetQueryBuilder("StagedItem", "s", sort, StagedFilterSql.Build(filter).AddIdSet("s", ids));
        return new LookupResult<StagedListItem>(restricted.All(tx, ListColumns, MapListItem), Builder(filter, sort).Count(tx));
    }

    public StagedItemDetail? Detail(IWithinTransactionExecutor tx, int id)
    {
        var parameters = new Dictionary<string, object?> { ["@Id"] = id };
        var item = tx.ExecuteQuery("SELECT s.* FROM StagedItem s WHERE s.Id = @Id", StagedItemRepository.Map, parameters).FirstOrDefault();
        if (item == null)
        {
            return null;
        }

        var collectionName = item.CollectionId.HasValue
            ? tx.ExecuteQuery("SELECT Name FROM Collection WHERE Id = @CollectionId", r => r.GetString("Name"),
                new Dictionary<string, object?> { ["@CollectionId"] = item.CollectionId.Value }).FirstOrDefault()
            : null;
        var sources = tx.ExecuteQuery("SELECT FullPath FROM StagedSourceFile WHERE StagedItemId = @Id ORDER BY Id", r => r.GetString("FullPath"), parameters);
        var warnings = tx.ExecuteQuery("SELECT * FROM StagedWarning WHERE StagedItemId = @Id ORDER BY Id", MapWarning, parameters);
        return new StagedItemDetail(item, collectionName, sources, warnings);
    }

    /// <summary>All warnings of the pending import, offset paged (page is 1-based).</summary>
    public OffsetResult<StagedWarningRow> Warnings(IWithinTransactionExecutor tx, int page, int pageSize)
    {
        var items = tx.ExecuteQuery(
            "SELECT * FROM StagedWarning ORDER BY Id LIMIT @Take OFFSET @Skip",
            MapWarning,
            new Dictionary<string, object?> { ["@Take"] = pageSize, ["@Skip"] = (page - 1) * pageSize });
        var total = tx.ExecuteQuery("SELECT COUNT(*) AS C FROM StagedWarning", r => r.GetInt("C"))[0];
        return new OffsetResult<StagedWarningRow>(items, total);
    }

    public PendingImportCounts Counts(IWithinTransactionExecutor tx)
    {
        var items = tx.ExecuteQuery(
            """
            SELECT COUNT(*) AS Total,
                COALESCE(SUM(Kind = 'New'), 0) AS NewCount,
                COALESCE(SUM(Kind = 'KnownIrrelevant'), 0) AS KnownIrrelevantCount,
                COALESCE(SUM(Kind = 'AlreadyInLibrary'), 0) AS AlreadyInLibraryCount,
                COALESCE(SUM(Kind <> 'AlreadyInLibrary' AND Decision = 'Undecided'), 0) AS UndecidedCount,
                COALESCE(SUM(Kind <> 'AlreadyInLibrary' AND Decision = 'Collection'), 0) AS CollectionCount,
                COALESCE(SUM(Kind <> 'AlreadyInLibrary' AND Decision = 'Irrelevant'), 0) AS IrrelevantCount,
                COALESCE(SUM(ImportError IS NOT NULL), 0) AS FailedCount
            FROM StagedItem
            """,
            r => (Total: r.GetInt("Total"), New: r.GetInt("NewCount"), Known: r.GetInt("KnownIrrelevantCount"), InLibrary: r.GetInt("AlreadyInLibraryCount"),
                Undecided: r.GetInt("UndecidedCount"), Collection: r.GetInt("CollectionCount"), Irrelevant: r.GetInt("IrrelevantCount"), Failed: r.GetInt("FailedCount")))[0];
        var warnings = tx.ExecuteQuery(
            "SELECT COUNT(*) AS Total, COALESCE(SUM(StagedItemId IS NULL), 0) AS Unstaged FROM StagedWarning",
            r => (Total: r.GetInt("Total"), Unstaged: r.GetInt("Unstaged")))[0];

        return new PendingImportCounts(
            items.Total, items.New, items.Known, items.InLibrary, items.Undecided, items.Collection, items.Irrelevant, items.Failed,
            warnings.Total, warnings.Unstaged);
    }

    /// <summary>Per year: the detected collection names and the assigned collections, with counts.</summary>
    public List<StagingYearNode> CollectionsTree(IWithinTransactionExecutor tx)
    {
        var yearCounts = tx.ExecuteQuery(
            "SELECT Year, COUNT(*) AS C FROM StagedItem WHERE Kind <> 'AlreadyInLibrary' GROUP BY Year",
            r => (Year: r.GetInt("Year"), Count: r.GetInt("C")));
        var detected = tx.ExecuteQuery(
            """
            SELECT Year, DetectedCollectionName AS Name, COUNT(*) AS C FROM StagedItem
            WHERE DetectedCollectionName IS NOT NULL AND Kind <> 'AlreadyInLibrary'
            GROUP BY Year, DetectedCollectionName ORDER BY DetectedCollectionName
            """,
            r => (Year: r.GetInt("Year"), Node: new StagingTreeNode(r.GetString("Name"), StagedCollectionNode.ForDetected(r.GetString("Name")), r.GetInt("C"), null)));
        var assigned = tx.ExecuteQuery(
            """
            SELECT s.Year, s.CollectionId, c.Name, COUNT(*) AS C FROM StagedItem s JOIN Collection c ON c.Id = s.CollectionId
            WHERE s.Decision = 'Collection' AND s.Kind <> 'AlreadyInLibrary'
            GROUP BY s.Year, s.CollectionId, c.Name
            """,
            r => (Year: r.GetInt("Year"), Node: new StagingTreeNode(r.GetString("Name"), StagedCollectionNode.ForCollection(r.GetInt("CollectionId")), r.GetInt("C"), r.GetInt("CollectionId"))));

        return yearCounts
            .Select(y => y.Year)
            .Concat(detected.Select(d => d.Year))
            .Distinct()
            .OrderByDescending(year => year)
            .Select(year => new StagingYearNode(
                year,
                yearCounts.Where(y => y.Year == year).Sum(y => y.Count),
                detected.Where(d => d.Year == year).Select(d => d.Node).ToList(),
                assigned.Where(a => a.Year == year).Select(a => a.Node).OrderBy(n => SearchKey.From(n.Name), StringComparer.Ordinal).ToList()))
            .ToList();
    }

    private static KeysetQueryBuilder Builder(StagedItemFilter filter, ListSort sort)
    {
        return new KeysetQueryBuilder("StagedItem", "s", sort, StagedFilterSql.Build(filter));
    }

    private static StagedWarningRow MapWarning(IRowParser row)
    {
        return new StagedWarningRow(
            row.GetInt("Id"),
            row.GetNullableInt("StagedItemId"),
            row.GetString("FullPath"),
            DbEnum.Parse<StagedWarningKind>(row.GetString("Kind")),
            row.GetString("Message"));
    }

    private static StagedListItem MapListItem(IRowParser row)
    {
        return new StagedListItem(
            row.GetInt("Id"),
            row.GetString("Sha256"),
            row.GetString("FileName"),
            DbEnum.Parse<MediaType>(row.GetString("MediaType")),
            row.GetString("Extension"),
            row.GetLong("FileSize"),
            DbTime.Read(row, "FileTimestampUtc"),
            row.GetInt("Year"),
            row.GetNullableInt("Orientation"),
            DbEnum.Parse<StagedItemKind>(row.GetString("Kind")),
            DbEnum.Parse<StagingDecision>(row.GetString("Decision")),
            row.GetNullableInt("CollectionId"),
            row.GetNullableString("CollectionName"),
            row.GetNullableInt("DetectedYear"),
            row.GetNullableString("DetectedCollectionName"),
            row.GetBool("HasYearConflict"),
            row.GetBool("IsBrowserUnsupported"),
            row.GetNullableString("ImportError"),
            row.GetBool("HasWarning"));
    }
}
