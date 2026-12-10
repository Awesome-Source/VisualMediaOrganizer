namespace VisualMediaOrganizer.Domain.Media;

/// <summary>A supported file type. <see cref="Extension"/> is lower-case without the leading dot.</summary>
public sealed record FileTypeInfo(
    string Extension,
    MediaType MediaType,
    string MimeType,
    bool BrowserCanDisplay,
    ThumbnailRenderer ThumbnailRenderer)
{
    /// <summary>The EXIF orientation can only be read for images GDI+ can open.</summary>
    public bool SupportsOrientation => MediaType == MediaType.Image && ThumbnailRenderer == ThumbnailRenderer.SystemDrawing;
}
