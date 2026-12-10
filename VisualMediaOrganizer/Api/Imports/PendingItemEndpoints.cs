using VisualMediaOrganizer.Api.Common;
using VisualMediaOrganizer.Application.Staging;
using VisualMediaOrganizer.Application.Thumbnails;
using VisualMediaOrganizer.Domain.Common;
using VisualMediaOrganizer.Infrastructure.Database;
using VisualMediaOrganizer.Infrastructure.Database.Queries;
using VisualMediaOrganizer.Infrastructure.Database.Queries.Staging;
using VisualMediaOrganizer.Infrastructure.FileSystem;

namespace VisualMediaOrganizer.Api.Imports;

/// <summary>
/// /api/imports/pending/...: the staging grid (keyset paging), ids, ranges, item detail, thumbnails, content from the
/// source, the collections tree, warnings, bulk decisions and timestamp edits.
/// </summary>
public static class PendingItemEndpoints
{
    public static void Map(RouteGroupBuilder api)
    {
        var pending = api.MapGroup("/imports/pending").WithTags("Import review");
        pending.MapGet("/items", List);
        pending.MapGet("/items/ids", Ids);
        pending.MapGet("/items/ids/range", IdsRange);
        pending.MapPost("/items/lookup", Lookup);
        pending.MapGet("/items/{id:int}", Detail);
        pending.MapGet("/items/{id:int}/neighbors", Neighbors);
        pending.MapGet("/items/{id:int}/thumbnail", Thumbnail);
        pending.MapGet("/items/{id:int}/content", Content);
        pending.MapPut("/items/{id:int}/file-timestamp", ChangeFileTimestamp);
        pending.MapGet("/collections", CollectionsTree);
        pending.MapGet("/warnings", Warnings);
        pending.MapPost("/actions/assign-collection", AssignCollection);
        pending.MapPost("/actions/mark-irrelevant", MarkIrrelevant);
        pending.MapPost("/actions/clear-decision", ClearDecision);
    }

    private static KeysetPageResponse<StagedListItem> List(
        [AsParameters] StagedListQuery query,
        string? cursor,
        int? pageSize,
        ReadOnlyDatabase database,
        StagedQueryRepository stagedQueries)
    {
        var filter = query.ToFilter();
        var sort = query.ToSort();
        var after = CursorCodec.Decode(cursor);
        var size = Paging.PageSize(pageSize);
        var page = database.Read(tx => stagedQueries.Page(tx, filter, sort, after, size));
        return new KeysetPageResponse<StagedListItem>(page.Items, CursorCodec.Encode(page.Next), page.TotalCount);
    }

    private static List<int> Ids([AsParameters] StagedListQuery query, ReadOnlyDatabase database, StagedQueryRepository stagedQueries)
    {
        var filter = query.ToFilter();
        var sort = query.ToSort();
        return database.Read(tx => stagedQueries.Ids(tx, filter, sort));
    }

    private static List<int> IdsRange(
        [AsParameters] StagedListQuery query,
        int fromId,
        int toId,
        ReadOnlyDatabase database,
        StagedQueryRepository stagedQueries)
    {
        var filter = query.ToFilter();
        var sort = query.ToSort();
        return database.Read(tx => stagedQueries.IdsRange(tx, filter, sort, fromId, toId));
    }

    /// <summary>The given items that still match the filter, so the grid can drop or refresh tiles after an action.</summary>
    private static LookupResult<StagedListItem> Lookup(
        [AsParameters] StagedListQuery query,
        IdsRequest request,
        ReadOnlyDatabase database,
        StagedQueryRepository stagedQueries)
    {
        var filter = query.ToFilter();
        var sort = query.ToSort();
        var ids = request.Ids ?? Array.Empty<int>();
        return database.Read(tx => stagedQueries.Lookup(tx, filter, sort, ids.ToList()));
    }

    private static NeighborIds Neighbors(int id, [AsParameters] StagedListQuery query, ReadOnlyDatabase database, StagedQueryRepository stagedQueries)
    {
        var filter = query.ToFilter();
        var sort = query.ToSort();
        return database.Read(tx => stagedQueries.Neighbors(tx, filter, sort, id));
    }

    private static StagedItemResponse Detail(int id, PendingImportQueryService queries)
    {
        return StagedItemResponse.From(queries.Detail(id));
    }

    private static async Task<IResult> Thumbnail(int id, string? size, ThumbnailService thumbnails, IFileSystem fileSystem, HttpResponse response)
    {
        var result = await thumbnails.ForStagedItemAsync(id, QueryParsing.ParseThumbnailSize(size));
        return MediaFileResults.Thumbnail(fileSystem, response, result);
    }

    /// <summary>The original file from the first available source path.</summary>
    private static IResult Content(int id, PendingImportQueryService queries, IFileSystem fileSystem)
    {
        var view = queries.Detail(id);
        var source = view.Sources.FirstOrDefault(s => s.Available)
            ?? throw new NotFoundException("The source is unavailable: none of the source paths can be reached.");
        return MediaFileResults.Content(fileSystem, source.Path, view.Detail.Item.File.MimeType);
    }

    private static StagedTimestampResult ChangeFileTimestamp(int id, FileTimestampRequest request, StagingDecisionService decisions)
    {
        return decisions.ChangeFileTimestamp(id, new StagedTimestampChange(request.FileTimestampUtc, request.CollectionId, request.NewCollectionName));
    }

    private static List<StagingYearNode> CollectionsTree(ReadOnlyDatabase database, StagedQueryRepository stagedQueries)
    {
        return database.Read(stagedQueries.CollectionsTree);
    }

    private static OffsetPageResponse<StagedWarningRow> Warnings(int? page, int? pageSize, ReadOnlyDatabase database, StagedQueryRepository stagedQueries)
    {
        var pageNumber = Paging.Page(page);
        var size = Paging.PageSize(pageSize);
        var result = database.Read(tx => stagedQueries.Warnings(tx, pageNumber, size));
        return new OffsetPageResponse<StagedWarningRow>(result.Items, result.TotalCount, pageNumber, size);
    }

    private static StagingAssignResult AssignCollection(AssignCollectionRequest request, StagingDecisionService decisions)
    {
        return decisions.AssignCollection(request.IdList, request.CollectionId, request.NewCollectionName);
    }

    private static CountResponse MarkIrrelevant(IdsRequest request, StagingDecisionService decisions)
    {
        var ids = request.Ids ?? Array.Empty<int>();
        decisions.MarkIrrelevant(ids);
        return new CountResponse(ids.Distinct().Count());
    }

    private static CountResponse ClearDecision(IdsRequest request, StagingDecisionService decisions)
    {
        var ids = request.Ids ?? Array.Empty<int>();
        decisions.ClearDecision(ids);
        return new CountResponse(ids.Distinct().Count());
    }
}
