using Apollo.Core.Interfaces;
using VisualMediaOrganizer.Domain.Common;
using VisualMediaOrganizer.Domain.Media;
using VisualMediaOrganizer.Domain.Tags;
using VisualMediaOrganizer.Infrastructure.Database.Repositories;

namespace VisualMediaOrganizer.Infrastructure.Database.Queries.Media;

/// <summary>Read-side queries of the library: keyset-paged grid, ids, ranges, neighbors, detail and selection summary.</summary>
public sealed class MediaQueryRepository
{
    private const string ListColumns =
        "m.Id, m.Sha256, m.FileName, m.MediaType, m.Extension, m.MimeType, m.FileSize, m.FileTimestampUtcTicks, m.Year, m.CollectionId, " +
        "m.Orientation, m.IsLabeled, m.IsLocated, m.IsPeopleTagged, m.IsFullyProcessed";

    public KeysetResult<MediaListItem> Page(IWithinTransactionExecutor tx, MediaFilter filter, ListSort sort, KeysetPosition? after, int pageSize)
    {
        return Builder(filter, sort).Page(tx, ListColumns, MapListItem, after, pageSize);
    }

    public List<int> Ids(IWithinTransactionExecutor tx, MediaFilter filter, ListSort sort)
    {
        return Builder(filter, sort).Ids(tx);
    }

    /// <summary>The matching ids between two items (inclusive) in sort order, for Shift+click ranges.</summary>
    public List<int> IdsRange(IWithinTransactionExecutor tx, MediaFilter filter, ListSort sort, int fromId, int toId)
    {
        var builder = Builder(filter, sort);
        var from = builder.PositionOf(tx, fromId) ?? throw new NotFoundException($"The media item {fromId} does not exist.");
        var to = builder.PositionOf(tx, toId) ?? throw new NotFoundException($"The media item {toId} does not exist.");
        return builder.IdsBetween(tx, from, to);
    }

    public NeighborIds Neighbors(IWithinTransactionExecutor tx, MediaFilter filter, ListSort sort, int id)
    {
        var builder = Builder(filter, sort);
        var position = builder.PositionOf(tx, id) ?? throw new NotFoundException($"The media item {id} does not exist.");
        return new NeighborIds(builder.Neighbor(tx, position, next: false), builder.Neighbor(tx, position, next: true));
    }

    /// <summary>The given items that still match the filter (in sort order) and the filter's total count, to refresh a grid after an action.</summary>
    public LookupResult<MediaListItem> Lookup(IWithinTransactionExecutor tx, MediaFilter filter, ListSort sort, IReadOnlyCollection<int> ids)
    {
        var restricted = new KeysetQueryBuilder("MediaItem", "m", sort, MediaFilterSql.Build(filter).AddIdSet("m", ids));
        return new LookupResult<MediaListItem>(restricted.All(tx, ListColumns, MapListItem), Builder(filter, sort).Count(tx));
    }

    public MediaDetail? Detail(IWithinTransactionExecutor tx, int id)
    {
        var parameters = new Dictionary<string, object?> { ["@Id"] = id };
        var item = tx.ExecuteQuery("SELECT m.* FROM MediaItem m WHERE m.Id = @Id", MediaItemRepository.Map, parameters).FirstOrDefault();
        if (item == null)
        {
            return null;
        }

        var collectionName = tx.ExecuteQuery(
            "SELECT Name FROM Collection WHERE Id = @CollectionId",
            r => r.GetString("Name"),
            new Dictionary<string, object?> { ["@CollectionId"] = item.CollectionId }).First();
        return new MediaDetail(
            item,
            collectionName,
            ItemTags(tx, TagKind.Label, parameters),
            ItemTags(tx, TagKind.Person, parameters),
            ItemTags(tx, TagKind.Location, parameters));
    }

    /// <summary>Summarizes the items of a selection (see <see cref="SelectionWriter"/>).</summary>
    public SelectionSummary SelectionSummary(IWithinTransactionExecutor tx, int selectionId)
    {
        var parameters = SelectionWriter.Parameters(selectionId);
        var inSelection = $"m.Id IN ({SelectionWriter.ItemIds})";

        var counts = tx.ExecuteQuery(
            $"""
            SELECT COUNT(*) AS C, COALESCE(SUM(m.NoLabel), 0) AS NoLabel, COALESCE(SUM(m.NoLocation), 0) AS NoLocation,
                COALESCE(SUM(m.NoPerson), 0) AS NoPerson
            FROM MediaItem m WHERE {inSelection}
            """,
            r => (Items: r.GetInt("C"), NoLabel: r.GetInt("NoLabel"), NoLocation: r.GetInt("NoLocation"), NoPerson: r.GetInt("NoPerson")),
            parameters)[0];
        var years = tx.ExecuteQuery($"SELECT DISTINCT m.Year FROM MediaItem m WHERE {inSelection} ORDER BY m.Year", r => r.GetInt("Year"), parameters);
        var collections = tx.ExecuteQuery($"SELECT DISTINCT m.CollectionId FROM MediaItem m WHERE {inSelection} ORDER BY m.CollectionId", r => r.GetInt("CollectionId"), parameters);

        return new SelectionSummary(
            counts.Items,
            years,
            collections,
            UsageOf(tx, TagKind.Label, parameters),
            UsageOf(tx, TagKind.Person, parameters),
            UsageOf(tx, TagKind.Location, parameters),
            counts.NoLabel,
            counts.NoLocation,
            counts.NoPerson);
    }

    private static List<TagUsage> UsageOf(IWithinTransactionExecutor tx, TagKind kind, Dictionary<string, object?> parameters)
    {
        return tx.ExecuteQuery(
            $"""
            SELECT t.Id, t.Name, COUNT(*) AS C FROM {TagTables.JoinTable(kind)} j JOIN {TagTables.TagTable(kind)} t ON t.Id = j.TagId
            WHERE j.MediaItemId IN ({SelectionWriter.ItemIds}) GROUP BY t.Id ORDER BY t.NameKey
            """,
            r => new TagUsage(r.GetInt("Id"), r.GetString("Name"), r.GetInt("C")),
            parameters);
    }

    private static List<TagReference> ItemTags(IWithinTransactionExecutor tx, TagKind kind, Dictionary<string, object?> parameters)
    {
        return tx.ExecuteQuery(
            $"SELECT t.Id, t.Name FROM {TagTables.JoinTable(kind)} j JOIN {TagTables.TagTable(kind)} t ON t.Id = j.TagId WHERE j.MediaItemId = @Id ORDER BY t.NameKey",
            r => new TagReference(r.GetInt("Id"), r.GetString("Name")),
            parameters);
    }

    private static KeysetQueryBuilder Builder(MediaFilter filter, ListSort sort)
    {
        return new KeysetQueryBuilder("MediaItem", "m", sort, MediaFilterSql.Build(filter));
    }

    private static MediaListItem MapListItem(IRowParser row)
    {
        return new MediaListItem(
            row.GetInt("Id"),
            row.GetString("Sha256"),
            row.GetString("FileName"),
            DbEnum.Parse<MediaType>(row.GetString("MediaType")),
            row.GetString("Extension"),
            row.GetString("MimeType"),
            row.GetLong("FileSize"),
            DbTime.Read(row, "FileTimestampUtc"),
            row.GetInt("Year"),
            row.GetInt("CollectionId"),
            row.GetNullableInt("Orientation"),
            row.GetBool("IsLabeled"),
            row.GetBool("IsLocated"),
            row.GetBool("IsPeopleTagged"),
            row.GetBool("IsFullyProcessed"));
    }
}
