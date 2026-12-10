using VisualMediaOrganizer.Api.Common;
using VisualMediaOrganizer.Application.Library;
using VisualMediaOrganizer.Domain.Tags;

namespace VisualMediaOrganizer.Api.Media;

/// <summary>/api/media/actions: library bulk actions. The ids go through the Selection table; each action is atomic.</summary>
public static class MediaActionEndpoints
{
    public static void Map(RouteGroupBuilder api)
    {
        var actions = api.MapGroup("/media/actions").WithTags("Media actions");
        actions.MapPost("/assign-collection", AssignCollection);
        actions.MapPost("/mark-irrelevant", MarkIrrelevant);
        actions.MapPost("/labels", (TagActionRequest request, MediaTaggingService service) => ApplyTags(TagKind.Label, request, service));
        actions.MapPost("/people", (TagActionRequest request, MediaTaggingService service) => ApplyTags(TagKind.Person, request, service));
        actions.MapPost("/locations", (TagActionRequest request, MediaTaggingService service) => ApplyTags(TagKind.Location, request, service));
    }

    private static AssignCollectionResult AssignCollection(AssignCollectionRequest request, AssignCollectionService service)
    {
        return service.Assign(request.IdList, request.CollectionId, request.NewCollectionName);
    }

    private static CountResponse MarkIrrelevant(IdsRequest request, MarkIrrelevantService service)
    {
        return new CountResponse(service.MarkIrrelevant(request.Ids ?? Array.Empty<int>()).Count);
    }

    private static CountResponse ApplyTags(TagKind kind, TagActionRequest request, MediaTaggingService service)
    {
        var ids = request.Ids ?? Array.Empty<int>();
        service.Apply(kind, new TagChangeRequest(ids, request.Add, request.Remove, request.None));
        return new CountResponse(ids.Distinct().Count());
    }
}
