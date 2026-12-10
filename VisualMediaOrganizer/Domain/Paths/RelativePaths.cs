namespace VisualMediaOrganizer.Domain.Paths;

/// <summary>Relative paths between full paths, computed on the strings alone (no file system access).</summary>
public static class RelativePaths
{
    private static readonly char[] Separators = [Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar];

    /// <summary>
    /// The part of <paramref name="fullPath"/> below <paramref name="folder"/> (case-insensitive), or an empty string
    /// for the folder itself. False if the path does not lie inside the folder. Both paths must be full paths.
    /// </summary>
    public static bool TryGetRelative(string folder, string fullPath, out string relative)
    {
        var trimmedFolder = folder.TrimEnd(Separators);
        var trimmedPath = fullPath.TrimEnd(Separators);
        relative = string.Empty;

        if (string.Equals(trimmedFolder, trimmedPath, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (trimmedPath.Length <= trimmedFolder.Length
            || !trimmedPath.StartsWith(trimmedFolder, StringComparison.OrdinalIgnoreCase)
            || Array.IndexOf(Separators, trimmedPath[trimmedFolder.Length]) < 0)
        {
            return false;
        }

        relative = trimmedPath[(trimmedFolder.Length + 1)..];
        return true;
    }
}
