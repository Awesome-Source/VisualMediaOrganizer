using Microsoft.Extensions.Logging;
using VisualMediaOrganizer.Infrastructure.FileSystem;

namespace VisualMediaOrganizer.Infrastructure.Thumbnails;

/// <summary>
/// Resolves the configured ffmpeg path once: an empty, relative or missing path means ffmpeg is unavailable
/// (logged once), so ffmpeg formats get placeholders.
/// </summary>
public sealed class FfmpegLocator
{
    private readonly Lazy<(string? Path, string? Problem)> _resolution;

    public FfmpegLocator(FfmpegOptions options, IFileSystem fileSystem, ILogger<FfmpegLocator> logger)
    {
        ConfiguredPath = options.ConfiguredPath;
        _resolution = new Lazy<(string?, string?)>(() =>
        {
            var result = Resolve(fileSystem, options.ConfiguredPath);
            if (result.Problem != null)
            {
                logger.LogWarning("ffmpeg is not used: {Problem}", result.Problem);
            }
            else
            {
                logger.LogInformation("Using ffmpeg at {Path}", result.Path);
            }

            return result;
        });
    }

    public string? ConfiguredPath { get; }

    /// <summary>The full path of the ffmpeg executable, or null if ffmpeg is not used.</summary>
    public string? ResolvedPath => _resolution.Value.Path;

    /// <summary>Why ffmpeg is not used; null when it is available.</summary>
    public string? Problem => _resolution.Value.Problem;

    public bool IsAvailable => ResolvedPath != null;

    public static (string? Path, string? Problem) Resolve(IFileSystem fileSystem, string? configuredPath)
    {
        if (string.IsNullOrWhiteSpace(configuredPath))
        {
            return (null, $"'{FfmpegOptions.ConfigurationKey}' is empty in config.json.");
        }

        var path = configuredPath.Trim();
        if (path == FfmpegOptions.Placeholder)
        {
            return (null, $"'{FfmpegOptions.ConfigurationKey}' in config.json still contains the placeholder {FfmpegOptions.Placeholder}.");
        }

        if (!Path.IsPathFullyQualified(path))
        {
            return (null, $"'{FfmpegOptions.ConfigurationKey}' must be the absolute path of ffmpeg.exe, but is '{path}'.");
        }

        if (!fileSystem.FileExists(path))
        {
            return (null, $"The configured ffmpeg executable '{path}' does not exist.");
        }

        return (fileSystem.GetFullPath(path), null);
    }
}
