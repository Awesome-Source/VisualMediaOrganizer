using VisualMediaOrganizer.Api.Common;
using VisualMediaOrganizer.Domain.Media;
using VisualMediaOrganizer.Infrastructure.Database.Queries;
using VisualMediaOrganizer.Infrastructure.Database.Queries.Media;

namespace VisualMediaOrganizer.Api.Media;

/// <summary>The filter and sort parameters shared by the library grid, ids, ranges and neighbors.</summary>
public sealed class MediaListQuery
{
    public int? Year { get; set; }
    public int? CollectionId { get; set; }
    public bool? Labeled { get; set; }
    public bool? Located { get; set; }
    public bool? PeopleTagged { get; set; }
    public bool? FullyProcessed { get; set; }
    public string? MediaType { get; set; }
    public int? LabelId { get; set; }
    public int? LocationId { get; set; }
    public int? PersonId { get; set; }
    public int? ImportJobId { get; set; }
    public string? Q { get; set; }
    public string? Sort { get; set; }
    public string? Dir { get; set; }

    public MediaFilter ToFilter()
    {
        return new MediaFilter
        {
            Year = Year,
            CollectionId = CollectionId,
            Labeled = Labeled,
            Located = Located,
            PeopleTagged = PeopleTagged,
            FullyProcessed = FullyProcessed,
            MediaType = QueryParsing.Enum<Domain.Media.MediaType>(MediaType, "mediaType"),
            LabelId = LabelId,
            LocationId = LocationId,
            PersonId = PersonId,
            ImportJobId = ImportJobId,
            Query = Q,
        };
    }

    public ListSort ToSort()
    {
        return QueryParsing.Sort(Sort, Dir);
    }
}

/// <summary>The full detail of a library item for the viewer.</summary>
public sealed record MediaDetailResponse(
    int Id,
    string Sha256,
    long FileSize,
    DateTime FileCreatedAtUtc,
    DateTime FileModifiedAtUtc,
    DateTime FileTimestampUtc,
    int Year,
    MediaType MediaType,
    string FileName,
    string Extension,
    string MimeType,
    bool BrowserCanDisplay,
    int? Orientation,
    int CollectionId,
    string CollectionName,
    IReadOnlyList<TagReference> Labels,
    IReadOnlyList<TagReference> People,
    IReadOnlyList<TagReference> Locations,
    bool NoLabel,
    bool NoLocation,
    bool NoPerson,
    bool IsLabeled,
    bool IsLocated,
    bool IsPeopleTagged,
    bool IsFullyProcessed,
    string StoredPath,
    int? ImportJobId,
    DateTime ImportedAtUtc,
    DateTime UpdatedAtUtc)
{
    public static MediaDetailResponse From(MediaDetail detail)
    {
        var item = detail.Item;
        var file = item.File;
        return new MediaDetailResponse(
            item.Id,
            file.Sha256,
            file.FileSize,
            file.FileCreatedAtUtc,
            file.FileModifiedAtUtc,
            file.FileTimestampUtc,
            file.Year,
            file.MediaType,
            file.FileName,
            file.Extension,
            file.MimeType,
            FileTypeRegistry.TryGetByExtension(file.Extension, out var fileType) && fileType.BrowserCanDisplay,
            file.Orientation,
            item.CollectionId,
            detail.CollectionName,
            detail.Labels,
            detail.People,
            detail.Locations,
            item.NoLabel,
            item.NoLocation,
            item.NoPerson,
            item.IsLabeled,
            item.IsLocated,
            item.IsPeopleTagged,
            item.IsFullyProcessed,
            item.StoredPath,
            item.ImportJobId,
            item.ImportedAtUtc,
            item.UpdatedAtUtc);
    }
}

/// <summary>
/// Body of the library tag actions: names to add (unknown names are created), ids to remove, and <c>none</c>: true marks the
/// items as having no label / location / person, false clears that mark, absent leaves it.
/// </summary>
public sealed record TagActionRequest(IReadOnlyList<int>? Ids, IReadOnlyList<string>? Add, IReadOnlyList<int>? Remove, bool? None);
