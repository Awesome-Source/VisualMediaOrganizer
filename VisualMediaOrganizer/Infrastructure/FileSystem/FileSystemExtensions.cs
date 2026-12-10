namespace VisualMediaOrganizer.Infrastructure.FileSystem;

/// <summary>Small conveniences built on <see cref="IFileSystem"/>.</summary>
public static class FileSystemExtensions
{
    /// <summary>Deletes a file if it exists; failures are ignored (best effort).</summary>
    public static void TryDeleteFile(this IFileSystem fileSystem, string path)
    {
        try
        {
            if (fileSystem.FileExists(path))
            {
                fileSystem.DeleteFile(path);
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    /// <summary>True if the folder contains at least one file or subfolder.</summary>
    public static bool HasEntries(this IFileSystem fileSystem, string folder)
    {
        return fileSystem.EnumerateEntries(folder).Any();
    }
}
