using VisualMediaOrganizer.Domain.Paths;

namespace VisualMediaOrganizer.Domain.Staging;

/// <summary>A collection detected from a prestructured input path &lt;root&gt;/&lt;YYYY&gt;/&lt;Collection&gt;/**.</summary>
public sealed record PrestructuredLocation(int Year, string CollectionName);

/// <summary>Detects year and collection from a path below a prestructured root.</summary>
public static class PrestructuredPathParser
{
    public const int MinYear = 1900;
    public const int MaxYear = 2100;

    /// <summary>
    /// Returns the detected collection for files inside &lt;root&gt;/&lt;YYYY&gt;/&lt;Collection&gt;/ (deeper folders
    /// belong to the first-level collection folder), or null for files directly in a year folder or outside year folders.
    /// </summary>
    public static PrestructuredLocation? Parse(string root, string fullPath)
    {
        if (!RelativePaths.TryGetRelative(root, fullPath, out var relative))
        {
            return null;
        }

        var segments = relative.Split(
            [Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar],
            StringSplitOptions.RemoveEmptyEntries);

        if (segments.Length < 3)
        {
            return null;
        }

        if (!TryParseYearFolder(segments[0], out var year))
        {
            return null;
        }

        return new PrestructuredLocation(year, segments[1]);
    }

    /// <summary>A year folder is named exactly four digits between 1900 and 2100.</summary>
    public static bool TryParseYearFolder(string folderName, out int year)
    {
        year = 0;
        if (folderName.Length != 4 || !folderName.All(char.IsAsciiDigit))
        {
            return false;
        }

        year = int.Parse(folderName, System.Globalization.CultureInfo.InvariantCulture);
        return year is >= MinYear and <= MaxYear;
    }
}
