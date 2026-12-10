namespace VisualMediaOrganizer.Infrastructure.Thumbnails;

/// <summary>
/// The ffmpeg executable configured in config.json (<c>FfmpegPath</c>). It is never stored in the DB.
/// Only an absolute path to an existing file is used; otherwise ffmpeg is not used.
/// </summary>
public sealed record FfmpegOptions(string? ConfiguredPath)
{
    public const string ConfigurationKey = "FfmpegPath";
    public const string Placeholder = "<FFMPEG_PATH>";

    public static FfmpegOptions None { get; } = new((string?)null);
}
