namespace VisualMediaOrganizer.Domain.Media;

/// <summary>
/// A library item. Every library item is relevant and belongs to exactly one collection.
/// <see cref="NoLabel"/>, <see cref="NoLocation"/> and <see cref="NoPerson"/> record that the item was explicitly
/// marked as having none of that kind; they exclude tags of that kind.
/// </summary>
public sealed record MediaItem(
    int Id,
    MediaFileData File,
    int CollectionId,
    int LabelCount,
    int LocationCount,
    int PersonCount,
    bool NoLabel,
    bool NoLocation,
    bool NoPerson,
    string StoredPath,
    int? ImportJobId,
    DateTime ImportedAtUtc,
    DateTime UpdatedAtUtc)
{
    public bool IsLabeled => LabelCount > 0 || NoLabel;
    public bool IsLocated => LocationCount > 0 || NoLocation;
    public bool IsPeopleTagged => PersonCount > 0 || NoPerson;
    public bool IsFullyProcessed => IsLabeled && IsLocated && IsPeopleTagged;
}
