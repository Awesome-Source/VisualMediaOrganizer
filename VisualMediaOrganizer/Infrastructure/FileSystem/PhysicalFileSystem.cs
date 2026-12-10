namespace VisualMediaOrganizer.Infrastructure.FileSystem;

/// <summary>The real file system (System.IO).</summary>
public sealed class PhysicalFileSystem : IFileSystem
{
    private const int ReadBufferSize = 1024 * 1024;
    private const int WriteBufferSize = 1024 * 1024;

    private static readonly EnumerationOptions RecursiveFileOptions = new()
    {
        RecurseSubdirectories = true,
        IgnoreInaccessible = true,
        AttributesToSkip = 0,
    };

    private static readonly EnumerationOptions FlatFileOptions = new()
    {
        RecurseSubdirectories = false,
        IgnoreInaccessible = true,
        AttributesToSkip = 0,
    };

    private static readonly EnumerationOptions EntryOptions = new()
    {
        RecurseSubdirectories = false,
        IgnoreInaccessible = false,
        AttributesToSkip = 0,
        ReturnSpecialDirectories = false,
    };

    public string GetFullPath(string path) => Path.GetFullPath(path);

    public bool FileExists(string path) => File.Exists(path);

    public long GetFileSize(string path) => new FileInfo(path).Length;

    public DateTime GetCreationTimeUtc(string path) => DateTime.SpecifyKind(File.GetCreationTimeUtc(path), DateTimeKind.Utc);

    public DateTime GetLastWriteTimeUtc(string path) => DateTime.SpecifyKind(File.GetLastWriteTimeUtc(path), DateTimeKind.Utc);

    public void SetCreationTimeUtc(string path, DateTime utc) => File.SetCreationTimeUtc(path, utc);

    public void SetLastWriteTimeUtc(string path, DateTime utc) => File.SetLastWriteTimeUtc(path, utc);

    public Stream OpenRead(string path)
    {
        return new FileStream(path, new FileStreamOptions
        {
            Mode = FileMode.Open,
            Access = FileAccess.Read,
            Share = FileShare.ReadWrite | FileShare.Delete,
            BufferSize = ReadBufferSize,
            Options = FileOptions.Asynchronous | FileOptions.SequentialScan,
        });
    }

    public Stream CreateNew(string path)
    {
        return new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, WriteBufferSize, FileOptions.Asynchronous);
    }

    public void CopyFile(string from, string to, bool overwrite) => File.Copy(from, to, overwrite);

    public void MoveFile(string from, string to, bool overwrite = false) => File.Move(from, to, overwrite);

    public void DeleteFile(string path) => File.Delete(path);

    public bool DirectoryExists(string path) => Directory.Exists(path);

    public void CreateDirectory(string path) => Directory.CreateDirectory(path);

    public void DeleteDirectory(string path, bool recursive = false) => Directory.Delete(path, recursive);

    public void MoveDirectory(string from, string to) => Directory.Move(from, to);

    public IEnumerable<string> EnumerateFiles(string path, bool recursive)
    {
        return Directory.EnumerateFiles(path, "*", recursive ? RecursiveFileOptions : FlatFileOptions);
    }

    public IEnumerable<string> EnumerateDirectories(string path)
    {
        return Directory.EnumerateDirectories(path, "*", FlatFileOptions);
    }

    public IEnumerable<FileSystemEntry> EnumerateEntries(string path)
    {
        return new DirectoryInfo(path)
            .EnumerateFileSystemInfos("*", EntryOptions)
            .Select(info => new FileSystemEntry(
                info.FullName,
                info.Name,
                info is DirectoryInfo,
                info.Attributes.HasFlag(FileAttributes.ReparsePoint)));
    }
}
