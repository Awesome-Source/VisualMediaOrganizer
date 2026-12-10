using VisualMediaOrganizer.Domain.Media;

namespace VisualMediaOrganizer.Infrastructure.Database.Queries.Media;

/// <summary>A tile of the library grid.</summary>
public sealed record MediaListItem(
    int Id,
    string Sha256,
    string FileName,
    MediaType MediaType,
    string Extension,
    string MimeType,
    long FileSize,
    DateTime FileTimestampUtc,
    int Year,
    int CollectionId,
    int? Orientation,
    bool IsLabeled,
    bool IsLocated,
    bool IsPeopleTagged,
    bool IsFullyProcessed);

/// <summary>A tag attached to an item.</summary>
public sealed record TagReference(int Id, string Name);

/// <summary>A tag with the number of items of a selection carrying it.</summary>
public sealed record TagUsage(int Id, string Name, int ItemCount);

/// <summary>Everything the viewer shows about a library item. The "none" flags are on <see cref="MediaItem"/>.</summary>
public sealed record MediaDetail(
    MediaItem Item,
    string CollectionName,
    IReadOnlyList<TagReference> Labels,
    IReadOnlyList<TagReference> People,
    IReadOnlyList<TagReference> Locations);

/// <summary>
/// What the action panel needs to know about a selection: years, collections, the tags on all/some items and how
/// many items are marked as having no label / location / person.
/// </summary>
public sealed record SelectionSummary(
    int ItemCount,
    IReadOnlyList<int> Years,
    IReadOnlyList<int> CollectionIds,
    IReadOnlyList<TagUsage> Labels,
    IReadOnlyList<TagUsage> People,
    IReadOnlyList<TagUsage> Locations,
    int ItemsWithNoLabel,
    int ItemsWithNoLocation,
    int ItemsWithNoPerson);
