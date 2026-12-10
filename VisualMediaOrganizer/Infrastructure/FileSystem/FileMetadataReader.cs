namespace VisualMediaOrganizer.Infrastructure.FileSystem;

public sealed record FileMetadata(long Size, DateTime CreatedUtc, DateTime ModifiedUtc);

/// <summary>Reads the file-system metadata: size, creation time and last-write time.</summary>
public sealed class FileMetadataReader
{
    private readonly IFileSystem _fileSystem;

    public FileMetadataReader(IFileSystem fileSystem)
    {
        _fileSystem = fileSystem;
    }

    public FileMetadata Read(string path)
    {
        if (!_fileSystem.FileExists(path))
        {
            throw new FileNotFoundException("The file does not exist.", path);
        }

        return new FileMetadata(
            _fileSystem.GetFileSize(path),
            DateTime.SpecifyKind(_fileSystem.GetCreationTimeUtc(path), DateTimeKind.Utc),
            DateTime.SpecifyKind(_fileSystem.GetLastWriteTimeUtc(path), DateTimeKind.Utc));
    }
}
