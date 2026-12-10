using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using VisualMediaOrganizer.Domain.Common;
using VisualMediaOrganizer.Domain.Media;
using VisualMediaOrganizer.Infrastructure.Database;
using VisualMediaOrganizer.Infrastructure.Database.Repositories;
using VisualMediaOrganizer.Infrastructure.FileSystem;
using VisualMediaOrganizer.Infrastructure.Thumbnails;

namespace VisualMediaOrganizer.Application.Thumbnails;

/// <summary>A rendered thumbnail file with its ETag, or a placeholder.</summary>
public sealed record ThumbnailResult(string? FilePath, string? ETag, PlaceholderKind? Placeholder)
{
    public static ThumbnailResult ForFile(string path, string eTag) => new(path, eTag, null);

    public static ThumbnailResult ForPlaceholder(PlaceholderKind kind) => new(null, null, kind);
}

/// <summary>
/// Provides the thumbnails of library items (cached under thumbnails/) and staged items (cached under staging/thumbnails/,
/// rendered from the first available source path). Falls back to a placeholder, logging a warning once per kind.
/// </summary>
public sealed class ThumbnailService
{
    private readonly ConcurrentDictionary<PlaceholderKind, bool> _warnedPlaceholders = new();
    private readonly ReadOnlyDatabase _database;
    private readonly MediaItemRepository _mediaItems;
    private readonly StagedItemRepository _stagedItems;
    private readonly MediaStorePaths _paths;
    private readonly IFileSystem _fileSystem;
    private readonly ThumbnailPaths _thumbnailPaths;
    private readonly ThumbnailGenerator _generator;
    private readonly FfmpegLocator _ffmpegLocator;
    private readonly ILogger<ThumbnailService> _logger;

    public ThumbnailService(
        ReadOnlyDatabase database,
        MediaItemRepository mediaItems,
        StagedItemRepository stagedItems,
        MediaStorePaths paths,
        IFileSystem fileSystem,
        ThumbnailPaths thumbnailPaths,
        ThumbnailGenerator generator,
        FfmpegLocator ffmpegLocator,
        ILogger<ThumbnailService> logger)
    {
        _database = database;
        _mediaItems = mediaItems;
        _stagedItems = stagedItems;
        _paths = paths;
        _fileSystem = fileSystem;
        _thumbnailPaths = thumbnailPaths;
        _generator = generator;
        _ffmpegLocator = ffmpegLocator;
        _logger = logger;
    }

    public async Task<ThumbnailResult> ForMediaItemAsync(int mediaItemId, ThumbnailSize size)
    {
        var item = _database.Read(tx => _mediaItems.GetById(tx, mediaItemId))
            ?? throw new NotFoundException($"The media item {mediaItemId} does not exist.");
        return await RenderAsync(item.File, _paths.ToAbsolute(item.StoredPath), _thumbnailPaths.Library(item.File.Sha256, size), size);
    }

    public async Task<ThumbnailResult> ForStagedItemAsync(int stagedItemId, ThumbnailSize size)
    {
        var (item, sources) = _database.Read(tx =>
        {
            var staged = _stagedItems.GetById(tx, stagedItemId);
            return (staged, staged == null ? new List<string>() : _stagedItems.GetSourcePaths(tx, staged.Id));
        });
        if (item == null)
        {
            throw new NotFoundException($"The staged item {stagedItemId} does not exist.");
        }

        var libraryThumbnail = _thumbnailPaths.Library(item.File.Sha256, size);
        if (_fileSystem.FileExists(libraryThumbnail))
        {
            return ThumbnailResult.ForFile(libraryThumbnail, ETag(item.File.Sha256, size));
        }

        var source = sources.FirstOrDefault(_fileSystem.FileExists);
        if (source == null)
        {
            return Placeholder(PlaceholderKind.SourceUnavailable);
        }

        return await RenderAsync(item.File, source, _thumbnailPaths.Staging(item.File.Sha256, size), size);
    }

    /// <summary>The ETag of a thumbnail: its SHA-256 plus the size.</summary>
    public static string ETag(string sha256, ThumbnailSize size)
    {
        return $"{sha256}-{size.FileSuffix()}";
    }

    private async Task<ThumbnailResult> RenderAsync(MediaFileData file, string sourcePath, string targetPath, ThumbnailSize size)
    {
        var placeholderKind = file.MediaType == MediaType.Video ? PlaceholderKind.Video : PlaceholderKind.Image;
        if (!FileTypeRegistry.TryGetByExtension(file.Extension, out var fileType) || !_fileSystem.FileExists(sourcePath))
        {
            return Placeholder(placeholderKind);
        }

        var rendered = await _generator.EnsureAsync(new ThumbnailRequest(sourcePath, fileType, file.Orientation, size, targetPath));
        return rendered ? ThumbnailResult.ForFile(targetPath, ETag(file.Sha256, size)) : Placeholder(placeholderKind);
    }

    private ThumbnailResult Placeholder(PlaceholderKind kind)
    {
        if (_warnedPlaceholders.TryAdd(kind, true))
        {
            _logger.LogWarning(
                "Serving a placeholder because no thumbnail could be rendered ({Kind}; ffmpeg available: {FfmpegAvailable}). This is logged once per kind.",
                kind,
                _ffmpegLocator.IsAvailable);
        }

        return ThumbnailResult.ForPlaceholder(kind);
    }
}
