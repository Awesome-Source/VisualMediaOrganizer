namespace VisualMediaOrganizer.Infrastructure.FileSystem;

/// <summary>One entry of a folder listing.</summary>
/// <param name="IsLink">True for junctions and symbolic links (reparse points).</param>
public sealed record FileSystemEntry(string FullPath, string Name, bool IsDirectory, bool IsLink);

/// <summary>
/// Every access to the file system goes through this interface: the app uses the physical file system,
/// tests an in-memory one. Failures surface as the usual .NET exceptions (IOException, FileNotFoundException, ...).
/// </summary>
public interface IFileSystem
{
    /// <summary>Resolves a relative path against the current directory and normalizes "." and "..".</summary>
    string GetFullPath(string path);

    bool FileExists(string path);

    long GetFileSize(string path);

    DateTime GetCreationTimeUtc(string path);

    DateTime GetLastWriteTimeUtc(string path);

    void SetCreationTimeUtc(string path, DateTime utc);

    void SetLastWriteTimeUtc(string path, DateTime utc);

    /// <summary>Opens a file for reading without blocking other readers, writers, moves or deletes.</summary>
    Stream OpenRead(string path);

    /// <summary>Creates a new file for exclusive writing; throws an IOException if it already exists.</summary>
    Stream CreateNew(string path);

    void CopyFile(string from, string to, bool overwrite);

    void MoveFile(string from, string to, bool overwrite = false);

    /// <summary>Deletes a file; a missing file is ignored.</summary>
    void DeleteFile(string path);

    bool DirectoryExists(string path);

    /// <summary>Creates the folder and all missing parents.</summary>
    void CreateDirectory(string path);

    void DeleteDirectory(string path, bool recursive = false);

    void MoveDirectory(string from, string to);

    /// <summary>The full paths of the files in a folder (inaccessible subfolders are skipped when recursing).</summary>
    IEnumerable<string> EnumerateFiles(string path, bool recursive);

    /// <summary>The full paths of the direct subfolders.</summary>
    IEnumerable<string> EnumerateDirectories(string path);

    /// <summary>The direct files and subfolders; throws if the folder cannot be listed.</summary>
    IEnumerable<FileSystemEntry> EnumerateEntries(string path);
}
