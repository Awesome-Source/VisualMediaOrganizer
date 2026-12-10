using VisualMediaOrganizer.Api.Common;
using VisualMediaOrganizer.Application.Tags;
using VisualMediaOrganizer.Domain.Common;
using VisualMediaOrganizer.Domain.Tags;
using VisualMediaOrganizer.Infrastructure.Database;
using VisualMediaOrganizer.Infrastructure.Database.Queries;
using VisualMediaOrganizer.Infrastructure.Database.Repositories;

namespace VisualMediaOrganizer.Api.Tags;

public sealed record TagResponse(int Id, string Name, int UsageCount, DateTime? LastUsedUtc)
{
    public static TagResponse From(Tag tag) => new(tag.Id, tag.Name, tag.UsageCount, tag.LastUsedUtc);
}

public sealed record TagNameRequest(string? Name);

/// <summary>
/// /api/labels, /api/people, /api/locations: recent list, autocomplete, paginated management list, create, rename, delete
/// and merge.
/// </summary>
public static class TagEndpoints
{
    public static void Map(RouteGroupBuilder api)
    {
        MapKind(api, "/labels", TagKind.Label);
        MapKind(api, "/people", TagKind.Person);
        MapKind(api, "/locations", TagKind.Location);
    }

    private static void MapKind(RouteGroupBuilder api, string prefix, TagKind kind)
    {
        var tags = api.MapGroup(prefix).WithTags("Tags");

        tags.MapGet("/recent", (ReadOnlyDatabase database, TagQueryRepository queries) =>
            database.Read(tx => queries.Recent(tx, kind)).Select(TagResponse.From).ToList());

        tags.MapGet("/autocomplete", (string? q, ReadOnlyDatabase database, TagQueryRepository queries) =>
            database.Read(tx => queries.Autocomplete(tx, kind, q)).Select(TagResponse.From).ToList());

        tags.MapGet("", (string? q, int? page, int? pageSize, ReadOnlyDatabase database, TagQueryRepository queries) =>
        {
            var pageNumber = Paging.Page(page);
            var size = Paging.PageSize(pageSize);
            var result = database.Read(tx => queries.List(tx, kind, q, pageNumber, size));
            return new OffsetPageResponse<TagResponse>(result.Items.Select(TagResponse.From).ToList(), result.TotalCount, pageNumber, size);
        });

        tags.MapGet("/{id:int}", (int id, ReadOnlyDatabase database, TagRepository repository) =>
            TagResponse.From(database.Read(tx => repository.GetById(tx, kind, id)) ?? throw new NotFoundException($"The tag {id} does not exist.")));

        tags.MapPost("", (TagNameRequest request, TagService service) =>
        {
            var tag = service.Create(kind, request.Name ?? string.Empty);
            return TypedResults.Created($"/api{prefix}/{tag.Id}", TagResponse.From(tag));
        });

        tags.MapPut("/{id:int}", (int id, TagNameRequest request, TagService service) =>
            TagResponse.From(service.Rename(kind, id, request.Name ?? string.Empty)));

        tags.MapDelete("/{id:int}", (int id, TagService service) =>
        {
            service.Delete(kind, id);
            return TypedResults.NoContent();
        });

        tags.MapPost("/{id:int}/merge-into/{targetId:int}", (int id, int targetId, TagService service) =>
        {
            service.Merge(kind, id, targetId);
            return TypedResults.NoContent();
        });
    }
}
