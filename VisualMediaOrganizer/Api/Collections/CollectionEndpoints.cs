using VisualMediaOrganizer.Application.Collections;
using VisualMediaOrganizer.Domain.Collections;
using VisualMediaOrganizer.Infrastructure.Database;
using VisualMediaOrganizer.Infrastructure.Database.Queries;

namespace VisualMediaOrganizer.Api.Collections;

public sealed record CollectionResponse(int Id, int Year, string Name)
{
    public static CollectionResponse From(Collection collection) => new(collection.Id, collection.Year, collection.Name);
}

public sealed record CreateCollectionRequest(int Year, string? Name);

public sealed record RenameCollectionRequest(string? Name);

/// <summary>/api/collections: list with counts, create, rename (renames the folders), delete and merge (same year).</summary>
public static class CollectionEndpoints
{
    public static void Map(RouteGroupBuilder api)
    {
        var collections = api.MapGroup("/collections").WithTags("Collections");

        collections.MapGet("", (int? year, ReadOnlyDatabase database, CollectionQueryRepository queries) =>
            database.Read(tx => queries.List(tx, year)));

        collections.MapPost("", (CreateCollectionRequest request, CollectionService service) =>
        {
            var collection = service.Create(request.Year, request.Name ?? string.Empty);
            return TypedResults.Created($"/api/collections/{collection.Id}", CollectionResponse.From(collection));
        });

        collections.MapPut("/{id:int}", (int id, RenameCollectionRequest request, CollectionService service) =>
            CollectionResponse.From(service.Rename(id, request.Name ?? string.Empty)));

        collections.MapDelete("/{id:int}", (int id, CollectionService service) =>
        {
            service.Delete(id);
            return TypedResults.NoContent();
        });

        collections.MapPost("/{id:int}/merge-into/{targetId:int}", (int id, int targetId, CollectionService service) =>
        {
            service.Merge(id, targetId);
            return TypedResults.NoContent();
        });
    }
}
