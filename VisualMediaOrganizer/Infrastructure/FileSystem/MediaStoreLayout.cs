namespace VisualMediaOrganizer.Infrastructure.FileSystem;

/// <summary>Creates the subfolders of the media store. The root itself is never created.</summary>
public sealed class MediaStoreLayout
{
    private readonly MediaStorePaths _paths;
    private readonly IFileSystem _fileSystem;

    public MediaStoreLayout(MediaStorePaths paths, IFileSystem fileSystem)
    {
        _paths = paths;
        _fileSystem = fileSystem;
    }

    public void Ensure()
    {
        _fileSystem.CreateDirectory(_paths.Library);
        _fileSystem.CreateDirectory(_paths.Trash);
        _fileSystem.CreateDirectory(_paths.Thumbnails);
        _fileSystem.CreateDirectory(_paths.StagingThumbnails);
        _fileSystem.CreateDirectory(_paths.DbBackups);
    }
}
