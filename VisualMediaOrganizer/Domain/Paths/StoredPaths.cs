using System.Globalization;
using VisualMediaOrganizer.Domain.Common;

namespace VisualMediaOrganizer.Domain.Paths;

/// <summary>Builds the relative paths (relative to the media store) of library and trash files and their keys.</summary>
public static class StoredPaths
{
    public const string LibraryFolderName = "library";
    public const string TrashFolderName = "trash";

    public static string LibraryFolder(int year, string collectionName)
    {
        return Path.Combine(LibraryFolderName, YearText(year), collectionName);
    }

    public static string TrashFolder(int year, string collectionName)
    {
        return Path.Combine(TrashFolderName, YearText(year), collectionName);
    }

    public static string LibraryFile(int year, string collectionName, string fileName)
    {
        return Path.Combine(LibraryFolder(year, collectionName), fileName);
    }

    public static string TrashFile(int year, string collectionName, string fileName)
    {
        return Path.Combine(TrashFolder(year, collectionName), fileName);
    }

    /// <summary>The unique key of a stored path (case-insensitive like Windows, Unicode-normalized).</summary>
    public static string Key(string storedPath)
    {
        return SearchKey.From(storedPath);
    }

    /// <summary>The key prefix that matches every file inside a folder.</summary>
    public static string FolderPrefixKey(string folderPath)
    {
        return Key(Path.TrimEndingDirectorySeparator(folderPath) + Path.DirectorySeparatorChar);
    }

    private static string YearText(int year)
    {
        return year.ToString(CultureInfo.InvariantCulture);
    }
}
