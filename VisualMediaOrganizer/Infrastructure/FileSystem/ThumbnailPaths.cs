using Microsoft.Extensions.Logging;
using VisualMediaOrganizer.Domain.Media;

namespace VisualMediaOrganizer.Infrastructure.FileSystem;

/// <summary>
/// Locations of thumbnail files (keyed by SHA-256, so they survive transitions between tables) and
/// the reuse of staged thumbnails for library items.
/// </summary>
public sealed class ThumbnailPaths
{
    private readonly MediaStorePaths _paths;
    private readonly IFileSystem _fileSystem;
    private readonly ILogger<ThumbnailPaths> _logger;

    public ThumbnailPaths(MediaStorePaths paths, IFileSystem fileSystem, ILogger<ThumbnailPaths> logger)
    {
        _paths = paths;
        _fileSystem = fileSystem;
        _logger = logger;
    }

    /// <summary>thumbnails/&lt;first 2 chars&gt;/&lt;sha256&gt;_&lt;size&gt;.jpg</summary>
    public string Library(string sha256, ThumbnailSize size)
    {
        var key = sha256.ToLowerInvariant();
        return Path.Combine(_paths.Thumbnails, key[..2], $"{key}_{size.FileSuffix()}.jpg");
    }

    /// <summary>staging/thumbnails/&lt;sha256&gt;_&lt;size&gt;.jpg</summary>
    public string Staging(string sha256, ThumbnailSize size)
    {
        return Path.Combine(_paths.StagingThumbnails, $"{sha256.ToLowerInvariant()}_{size.FileSuffix()}.jpg");
    }

    /// <summary>Copies already generated staged thumbnails into thumbnails/ (best effort).</summary>
    public void ReuseStagedThumbnails(string sha256)
    {
        foreach (var size in Enum.GetValues<ThumbnailSize>())
        {
            var staged = Staging(sha256, size);
            var library = Library(sha256, size);
            if (!_fileSystem.FileExists(staged) || _fileSystem.FileExists(library))
            {
                continue;
            }

            var temp = library + ".tmp";
            try
            {
                _fileSystem.CreateDirectory(Path.GetDirectoryName(library)!);
                _fileSystem.CopyFile(staged, temp, overwrite: true);
                _fileSystem.MoveFile(temp, library, overwrite: false);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                _logger.LogDebug(exception, "Could not reuse staged thumbnail {Thumbnail}", staged);
                _fileSystem.TryDeleteFile(temp);
            }
        }
    }
}
