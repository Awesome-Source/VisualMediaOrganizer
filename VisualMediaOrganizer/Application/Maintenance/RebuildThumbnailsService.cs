using Microsoft.Extensions.Logging;
using VisualMediaOrganizer.Application.Guards;
using VisualMediaOrganizer.Infrastructure.FileSystem;
using VisualMediaOrganizer.Infrastructure.Jobs;

namespace VisualMediaOrganizer.Application.Maintenance;

/// <summary>Clears thumbnails/; thumbnails are regenerated lazily on the next request.</summary>
public sealed class RebuildThumbnailsService
{
    private readonly JobCoordinator _coordinator;
    private readonly GuardService _guard;
    private readonly MediaStorePaths _paths;
    private readonly IFileSystem _fileSystem;
    private readonly ILogger<RebuildThumbnailsService> _logger;

    public RebuildThumbnailsService(JobCoordinator coordinator, GuardService guard, MediaStorePaths paths, IFileSystem fileSystem, ILogger<RebuildThumbnailsService> logger)
    {
        _coordinator = coordinator;
        _guard = guard;
        _paths = paths;
        _fileSystem = fileSystem;
        _logger = logger;
    }

    /// <summary>Returns the number of deleted thumbnail files.</summary>
    public int Rebuild()
    {
        using (_coordinator.EnterAction(_guard.EnsureCanRunMaintenance))
        {
            var deleted = 0;
            if (_fileSystem.DirectoryExists(_paths.Thumbnails))
            {
                foreach (var file in _fileSystem.EnumerateFiles(_paths.Thumbnails, recursive: true).ToList())
                {
                    try
                    {
                        _fileSystem.DeleteFile(file);
                        deleted++;
                    }
                    catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                    {
                        _logger.LogWarning("Could not delete thumbnail {File}: {Error}", file, exception.Message);
                    }
                }

                foreach (var folder in _fileSystem.EnumerateDirectories(_paths.Thumbnails).ToList())
                {
                    try
                    {
                        if (!_fileSystem.HasEntries(folder))
                        {
                            _fileSystem.DeleteDirectory(folder);
                        }
                    }
                    catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                    {
                        _logger.LogDebug(exception, "Could not delete thumbnail folder {Folder}", folder);
                    }
                }
            }

            _fileSystem.CreateDirectory(_paths.Thumbnails);
            _logger.LogInformation("Deleted {Count} thumbnails; they are regenerated on demand", deleted);
            return deleted;
        }
    }
}
