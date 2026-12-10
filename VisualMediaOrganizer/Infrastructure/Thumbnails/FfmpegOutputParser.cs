using System.Globalization;
using System.Text.RegularExpressions;

namespace VisualMediaOrganizer.Infrastructure.Thumbnails;

/// <summary>Parses ffmpeg's console output: the version banner and the media duration.</summary>
public static partial class FfmpegOutputParser
{
    /// <summary>
    /// Reads "ffmpeg version 7.1-full_build ..." → ("7.1-full_build", 7). Git builds without a release number
    /// ("N-11234-g…", "2024-03-14-git-…") give a null major version.
    /// </summary>
    public static (string? Version, int? Major) ParseVersion(string output)
    {
        var match = VersionRegex().Match(output);
        if (!match.Success)
        {
            return (null, null);
        }

        var version = match.Groups[1].Value;
        var major = MajorRegex().Match(version);
        return major.Success && int.TryParse(major.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var number)
            ? (version, number)
            : (version, null);
    }

    /// <summary>Reads "Duration: 00:01:23.45"; null for "Duration: N/A" or when missing.</summary>
    public static TimeSpan? ParseDuration(string output)
    {
        var match = DurationRegex().Match(output);
        if (!match.Success)
        {
            return null;
        }

        var hours = int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
        var minutes = int.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture);
        var seconds = double.Parse(match.Groups[3].Value, CultureInfo.InvariantCulture);
        return TimeSpan.FromHours(hours) + TimeSpan.FromMinutes(minutes) + TimeSpan.FromSeconds(seconds);
    }

    [GeneratedRegex(@"ffmpeg version (\S+)", RegexOptions.IgnoreCase)]
    private static partial Regex VersionRegex();

    [GeneratedRegex(@"^n?(\d{1,2})\.\d+")]
    private static partial Regex MajorRegex();

    [GeneratedRegex(@"Duration:\s*(\d+):(\d{2}):(\d{2}(?:\.\d+)?)")]
    private static partial Regex DurationRegex();
}
