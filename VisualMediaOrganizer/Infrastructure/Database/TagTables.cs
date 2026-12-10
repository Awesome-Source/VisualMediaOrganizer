using VisualMediaOrganizer.Domain.Tags;

namespace VisualMediaOrganizer.Infrastructure.Database;

/// <summary>Maps a tag kind to its table, join table and its counter and "none" columns on MediaItem.</summary>
public static class TagTables
{
    public static string TagTable(TagKind kind)
    {
        return kind switch
        {
            TagKind.Label => "Label",
            TagKind.Person => "Person",
            TagKind.Location => "Location",
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };
    }

    /// <summary>The join table (MediaItemId, TagId).</summary>
    public static string JoinTable(TagKind kind)
    {
        return kind switch
        {
            TagKind.Label => "MediaLabel",
            TagKind.Person => "MediaPerson",
            TagKind.Location => "MediaLocation",
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };
    }

    /// <summary>The counter column on MediaItem.</summary>
    public static string CountColumn(TagKind kind)
    {
        return kind switch
        {
            TagKind.Label => "LabelCount",
            TagKind.Person => "PersonCount",
            TagKind.Location => "LocationCount",
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };
    }

    /// <summary>The flag column on MediaItem marking that the item has none of this kind.</summary>
    public static string NoneColumn(TagKind kind)
    {
        return kind switch
        {
            TagKind.Label => "NoLabel",
            TagKind.Person => "NoPerson",
            TagKind.Location => "NoLocation",
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };
    }
}
