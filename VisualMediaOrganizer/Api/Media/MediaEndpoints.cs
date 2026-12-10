using VisualMediaOrganizer.Api.Common;
using VisualMediaOrganizer.Application.Library;
using VisualMediaOrganizer.Application.Thumbnails;
using VisualMediaOrganizer.Domain.Common;
using VisualMediaOrganizer.Infrastructure.Database;
using VisualMediaOrganizer.Infrastructure.Database.Queries;
using VisualMediaOrganizer.Infrastructure.Database.Queries.Media;
using VisualMediaOrganizer.Infrastructure.Database.Repositories;
using VisualMediaOrganizer.Infrastructure.FileSystem;

namespace VisualMediaOrganizer.Api.Media;

/// <summary>/api/media: the library grid (keyset paging), ids, ranges, detail, thumbnails, content, neighbors, timestamp edits.</summary>
public static class MediaEndpoints
{
    public static void Map(RouteGroupBuilder api)
    {
        var media = api.MapGroup("/media").WithTags("Media");
        media.MapGet("", List);
        media.MapGet("/ids", Ids);
        media.MapGet("/ids/range", IdsRange);
        media.MapPost("/lookup", Lookup);
        media.MapGet("/{id:int}", Detail);
        media.MapGet("/{id:int}/thumbnail", Thumbnail);
        media.MapGet("/{id:int}/content", Content);
        media.MapGet("/{id:int}/neighbors", Neighbors);
        media.MapPut("/{id:int}/file-timestamp", ChangeFileTimestamp);
        media.MapPost("/selection-summary", Summarize);
    }

    private static KeysetPageResponse<MediaListItem> List(
        [AsParameters] MediaListQuery query,
        string? cursor,
        int? pageSize,
        ReadOnlyDatabase database,
        MediaQueryRepository mediaQueries)
    {
        var filter = query.ToFilter();
        var sort = query.ToSort();
        var after = CursorCodec.Decode(cursor);
        var size = Paging.PageSize(pageSize);
        var page = database.Read(tx => mediaQueries.Page(tx, filter, sort, after, size));
        return new KeysetPageResponse<MediaListItem>(page.Items, CursorCodec.Encode(page.Next), page.TotalCount);
    }

    private static List<int> Ids([AsParameters] MediaListQuery query, ReadOnlyDatabase database, MediaQueryRepository mediaQueries)
    {
        var filter = query.ToFilter();
        var sort = query.ToSort();
        return database.Read(tx => mediaQueries.Ids(tx, filter, sort));
    }

    private static List<int> IdsRange(
        [AsParameters] MediaListQuery query,
        int fromId,
        int toId,
        ReadOnlyDatabase database,
        MediaQueryRepository mediaQueries)
    {
        var filter = query.ToFilter();
        var sort = query.ToSort();
        return database.Read(tx => mediaQueries.IdsRange(tx, filter, sort, fromId, toId));
    }

    /// <summary>The given items that still match the filter, so the grid can drop or refresh tiles after an action.</summary>
    private static LookupResult<MediaListItem> Lookup(
        [AsParameters] MediaListQuery query,
        IdsRequest request,
        ReadOnlyDatabase database,
        MediaQueryRepository mediaQueries)
    {
        var filter = query.ToFilter();
        var sort = query.ToSort();
        var ids = request.Ids ?? Array.Empty<int>();
        return database.Read(tx => mediaQueries.Lookup(tx, filter, sort, ids.ToList()));
    }

    private static MediaDetailResponse Detail(int id, ReadOnlyDatabase database, MediaQueryRepository mediaQueries)
    {
        var detail = database.Read(tx => mediaQueries.Detail(tx, id)) ?? throw new NotFoundException($"The media item {id} does not exist.");
        return MediaDetailResponse.From(detail);
    }

    private static async Task<IResult> Thumbnail(int id, string? size, ThumbnailService thumbnails, IFileSystem fileSystem, HttpResponse response)
    {
        var result = await thumbnails.ForMediaItemAsync(id, QueryParsing.ParseThumbnailSize(size));
        return MediaFileResults.Thumbnail(fileSystem, response, result);
    }

    private static IResult Content(int id, ReadOnlyDatabase database, MediaItemRepository mediaItems, MediaStorePaths paths, IFileSystem fileSystem)
    {
        var item = database.Read(tx => mediaItems.GetById(tx, id)) ?? throw new NotFoundException($"The media item {id} does not exist.");
        return MediaFileResults.Content(fileSystem, paths.ToAbsolute(item.StoredPath), item.File.MimeType);
    }

    private static NeighborIds Neighbors(int id, [AsParameters] MediaListQuery query, ReadOnlyDatabase database, MediaQueryRepository mediaQueries)
    {
        var filter = query.ToFilter();
        var sort = query.ToSort();
        return database.Read(tx => mediaQueries.Neighbors(tx, filter, sort, id));
    }

    private static FileTimestampResult ChangeFileTimestamp(int id, FileTimestampRequest request, FileTimestampService service)
    {
        return service.Change(id, new FileTimestampChange(request.FileTimestampUtc, request.CollectionId, request.NewCollectionName));
    }

    private static SelectionSummary Summarize(IdsRequest request, SelectionSummaryService service)
    {
        return service.Summarize(request.Ids ?? Array.Empty<int>());
    }
}
