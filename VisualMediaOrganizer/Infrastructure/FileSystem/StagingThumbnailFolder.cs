using Microsoft.Extensions.Logging;

namespace VisualMediaOrganizer.Infrastructure.FileSystem;

/// <summary>The staging/thumbnails/ folder, cleared whenever the pending import is resolved.</summary>
public sealed class StagingThumbnailFolder
{
    private readonly MediaStorePaths _paths;
    private readonly IFileSystem _fileSystem;
    private readonly ILogger<StagingThumbnailFolder> _logger;

    public StagingThumbnailFolder(MediaStorePaths paths, IFileSystem fileSystem, ILogger<StagingThumbnailFolder> logger)
    {
        _paths = paths;
        _fileSystem = fileSystem;
        _logger = logger;
    }

    /// <summary>Deletes staging/thumbnails/ with its content and recreates it empty.</summary>
    public void Clear()
    {
        try
        {
            if (_fileSystem.DirectoryExists(_paths.StagingThumbnails))
            {
                _fileSystem.DeleteDirectory(_paths.StagingThumbnails, recursive: true);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning(exception, "Could not delete {Folder}", _paths.StagingThumbnails);
        }

        _fileSystem.CreateDirectory(_paths.StagingThumbnails);
    }
}
