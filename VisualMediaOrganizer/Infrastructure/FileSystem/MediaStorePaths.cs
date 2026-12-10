using VisualMediaOrganizer.Domain.Paths;

namespace VisualMediaOrganizer.Infrastructure.FileSystem;

/// <summary>Absolute locations inside the media store and conversion between relative and absolute paths.</summary>
public sealed class MediaStorePaths
{
    public const string DatabaseFileName = "VisualMediaOrganizer.db";
    public const string StoreMoveJournalFileName = "store_moves.json";

    private readonly IFileSystem _fileSystem;

    public MediaStorePaths(string root, IFileSystem fileSystem)
    {
        _fileSystem = fileSystem;
        Root = Path.TrimEndingDirectorySeparator(fileSystem.GetFullPath(root));
    }

    public string Root { get; }
    public string DatabaseFile => Path.Combine(Root, DatabaseFileName);
    public string Library => Path.Combine(Root, StoredPaths.LibraryFolderName);
    public string Trash => Path.Combine(Root, StoredPaths.TrashFolderName);
    public string Thumbnails => Path.Combine(Root, "thumbnails");
    public string Staging => Path.Combine(Root, "staging");
    public string StagingThumbnails => Path.Combine(Staging, "thumbnails");
    public string DbBackups => Path.Combine(Root, "db_backups");
    public string StoreMoveJournal => Path.Combine(Root, StoreMoveJournalFileName);

    /// <summary>Converts a path relative to the media store into an absolute one; refuses paths that leave the store.</summary>
    public string ToAbsolute(string relativePath)
    {
        var fullPath = _fileSystem.GetFullPath(Path.Combine(Root, relativePath));
        if (!IsInsideOrEqual(fullPath, Root))
        {
            throw new InvalidOperationException($"The path '{relativePath}' points outside of the media store.");
        }

        return fullPath;
    }

    /// <summary>Converts an absolute path inside the media store into a relative one ("." for the store itself).</summary>
    public string ToRelative(string absolutePath)
    {
        if (!RelativePaths.TryGetRelative(Root, _fileSystem.GetFullPath(absolutePath), out var relative))
        {
            throw new InvalidOperationException($"The path '{absolutePath}' lies outside of the media store.");
        }

        return relative.Length == 0 ? "." : relative;
    }

    /// <summary>True if the path is the media store or lies inside it.</summary>
    public bool IsInsideStore(string path)
    {
        return IsInsideOrEqual(_fileSystem.GetFullPath(path), Root);
    }

    /// <summary>True if the media store lies inside the given folder (or is the folder).</summary>
    public bool IsContainedIn(string path)
    {
        return IsInsideOrEqual(Root, _fileSystem.GetFullPath(path));
    }

    public static bool IsInsideOrEqual(string path, string folder)
    {
        return WithTrailingSeparator(path).StartsWith(WithTrailingSeparator(folder), StringComparison.OrdinalIgnoreCase);
    }

    private static string WithTrailingSeparator(string path)
    {
        var trimmed = Path.TrimEndingDirectorySeparator(path);
        return trimmed.EndsWith(Path.DirectorySeparatorChar) ? trimmed : trimmed + Path.DirectorySeparatorChar;
    }
}
