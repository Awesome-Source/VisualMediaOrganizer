using VisualMediaOrganizer.Domain.Media;
using VisualMediaOrganizer.Infrastructure.FileSystem;
using VisualMediaOrganizer.Infrastructure.Thumbnails;

namespace VisualMediaOrganizer.Application.Settings;

/// <summary>The read-only settings: media store, database location, ffmpeg (from config.json) and supported file types.</summary>
public sealed record SettingsInfo(
    string MediaStorePath,
    string DatabasePath,
    string? FfmpegPath,
    bool FfmpegAvailable,
    string? FfmpegProblem,
    IReadOnlyList<FileTypeInfo> SupportedFileTypes);

public sealed record FfmpegTestResult(bool Works, string? Path, string? Version, int? MajorVersion, string? Warning, string? Error);

/// <summary>Reports the settings and tests ffmpeg. Nothing is editable: all values come from config.json or code.</summary>
public sealed class SettingsService
{
    public const int RecommendedFfmpegMajorVersion = 7;

    private readonly MediaStorePaths _paths;
    private readonly FfmpegLocator _ffmpegLocator;
    private readonly FfmpegRunner _ffmpegRunner;

    public SettingsService(MediaStorePaths paths, FfmpegLocator ffmpegLocator, FfmpegRunner ffmpegRunner)
    {
        _paths = paths;
        _ffmpegLocator = ffmpegLocator;
        _ffmpegRunner = ffmpegRunner;
    }

    public SettingsInfo Get()
    {
        return new SettingsInfo(
            _paths.Root,
            _paths.DatabaseFile,
            _ffmpegLocator.ConfiguredPath,
            _ffmpegLocator.IsAvailable,
            _ffmpegLocator.Problem,
            FileTypeRegistry.All);
    }

    /// <summary>Runs ffmpeg and reports its version, with a warning below version 7 (older versions are still used).</summary>
    public async Task<FfmpegTestResult> TestFfmpegAsync()
    {
        if (!_ffmpegLocator.IsAvailable)
        {
            return new FfmpegTestResult(false, _ffmpegLocator.ConfiguredPath, null, null, null, _ffmpegLocator.Problem);
        }

        try
        {
            var output = await _ffmpegRunner.GetVersionOutputAsync() ?? string.Empty;
            var (version, major) = FfmpegOutputParser.ParseVersion(output);
            if (version == null)
            {
                return new FfmpegTestResult(false, _ffmpegLocator.ResolvedPath, null, null, null, "The program did not report an ffmpeg version.");
            }

            return new FfmpegTestResult(true, _ffmpegLocator.ResolvedPath, version, major, VersionWarning(major), null);
        }
        catch (Exception exception) when (exception is System.ComponentModel.Win32Exception or TimeoutException or InvalidOperationException or IOException)
        {
            return new FfmpegTestResult(false, _ffmpegLocator.ResolvedPath, null, null, null, exception.Message);
        }
    }

    public static string? VersionWarning(int? major)
    {
        if (major == null)
        {
            return $"The ffmpeg version could not be determined. ffmpeg {RecommendedFfmpegMajorVersion} or newer is recommended.";
        }

        return major < RecommendedFfmpegMajorVersion
            ? $"ffmpeg {major} is older than the recommended version {RecommendedFfmpegMajorVersion}: HEIC images may be rendered badly. It is still used."
            : null;
    }
}
