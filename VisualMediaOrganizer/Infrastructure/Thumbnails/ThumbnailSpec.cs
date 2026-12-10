using VisualMediaOrganizer.Domain.Media;

namespace VisualMediaOrganizer.Infrastructure.Thumbnails;

/// <summary>Target size and JPEG quality of a thumbnail size (longest edge, never upscaled).</summary>
/// <param name="FfmpegQuality">ffmpeg's -q:v scale (2 = best … 31 = worst), roughly matching <paramref name="JpegQuality"/>.</param>
public sealed record ThumbnailSpec(int MaxEdge, int JpegQuality, int FfmpegQuality)
{
    public static ThumbnailSpec Small { get; } = new(320, 80, 5);
    public static ThumbnailSpec Large { get; } = new(1920, 85, 3);

    public static ThumbnailSpec For(ThumbnailSize size)
    {
        return size == ThumbnailSize.Small ? Small : Large;
    }
}
