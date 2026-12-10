using Microsoft.Extensions.Logging;

namespace VisualMediaOrganizer.Infrastructure.FileSystem;

/// <summary>
/// Best-effort removal of empty collection and year folders inside library/ and trash/.
/// The library/ and trash/ folders themselves are never removed.
/// </summary>
public sealed class EmptyFolderCleaner
{
    private readonly MediaStorePaths _paths;
    private readonly IFileSystem _fileSystem;
    private readonly ILogger<EmptyFolderCleaner> _logger;

    public EmptyFolderCleaner(MediaStorePaths paths, IFileSystem fileSystem, ILogger<EmptyFolderCleaner> logger)
    {
        _paths = paths;
        _fileSystem = fileSystem;
        _logger = logger;
    }

    /// <summary>Removes the parent folders of a removed file or folder while they are empty.</summary>
    public void RemoveEmptyParents(string absolutePath)
    {
        RemoveEmptyFoldersUpwards(Path.GetDirectoryName(absolutePath));
    }

    /// <summary>Removes the folder if it is empty, then its parents while they are empty. Returns false if the folder is not empty.</summary>
    public bool RemoveFolderIfEmpty(string absoluteFolder)
    {
        if (_fileSystem.DirectoryExists(absoluteFolder) && _fileSystem.HasEntries(absoluteFolder))
        {
            return false;
        }

        RemoveEmptyFoldersUpwards(absoluteFolder);
        return true;
    }

    private void RemoveEmptyFoldersUpwards(string? folder)
    {
        while (folder != null && IsRemovable(folder))
        {
            try
            {
                if (_fileSystem.DirectoryExists(folder))
                {
                    if (_fileSystem.HasEntries(folder))
                    {
                        return;
                    }

                    _fileSystem.DeleteDirectory(folder);
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                _logger.LogDebug(exception, "Could not remove empty folder {Folder}", folder);
                return;
            }

            folder = Path.GetDirectoryName(folder);
        }
    }

    private bool IsRemovable(string folder)
    {
        return IsStrictlyInside(folder, _paths.Library) || IsStrictlyInside(folder, _paths.Trash);
    }

    private bool IsStrictlyInside(string folder, string root)
    {
        return MediaStorePaths.IsInsideOrEqual(folder, root)
            && !string.Equals(
                Path.TrimEndingDirectorySeparator(_fileSystem.GetFullPath(folder)),
                Path.TrimEndingDirectorySeparator(root),
                StringComparison.OrdinalIgnoreCase);
    }
}
