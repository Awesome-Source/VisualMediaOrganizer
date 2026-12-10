namespace VisualMediaOrganizer.Domain.Media;

/// <summary>Thumbnail sizes (JPEG, longest edge, never upscaled).</summary>
public enum ThumbnailSize
{
    /// <summary>320 px, quality 80: grids and lists.</summary>
    Small,

    /// <summary>1920 px, quality 85: viewer, unsupported formats, video poster.</summary>
    Large
}

public static class ThumbnailSizeExtensions
{
    public static string FileSuffix(this ThumbnailSize size)
    {
        return size == ThumbnailSize.Small ? "small" : "large";
    }
}
