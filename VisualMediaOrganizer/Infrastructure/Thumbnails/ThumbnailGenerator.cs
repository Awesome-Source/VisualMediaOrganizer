using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using VisualMediaOrganizer.Domain.Media;
using VisualMediaOrganizer.Infrastructure.FileSystem;

namespace VisualMediaOrganizer.Infrastructure.Thumbnails;

/// <summary>What to render: the source file, its type and orientation, and where the thumbnail belongs.</summary>
public sealed record ThumbnailRequest(string SourcePath, FileTypeInfo FileType, int? Orientation, ThumbnailSize Size, string TargetPath);

/// <summary>
/// Generates thumbnails lazily: GDI+ for its formats (falling back to ffmpeg), ffmpeg for videos and the other images.
/// Only one generation per thumbnail runs at a time (concurrent requests wait for it), parallelism is bounded, and a
/// thumbnail is written to a temp file and renamed into place. Nothing is saved when rendering is impossible.
/// </summary>
public sealed class ThumbnailGenerator
{
    private readonly ConcurrentDictionary<string, Lazy<Task<bool>>> _inFlight = new(StringComparer.OrdinalIgnoreCase);
    private readonly SemaphoreSlim _parallelism;
    private readonly GdiThumbnailRenderer _gdi;
    private readonly FfmpegRunner _ffmpeg;
    private readonly FfmpegLocator _ffmpegLocator;
    private readonly IFileSystem _fileSystem;
    private readonly ILogger<ThumbnailGenerator> _logger;

    public ThumbnailGenerator(
        GdiThumbnailRenderer gdi,
        FfmpegRunner ffmpeg,
        FfmpegLocator ffmpegLocator,
        IFileSystem fileSystem,
        ThumbnailOptions options,
        ILogger<ThumbnailGenerator> logger)
    {
        _gdi = gdi;
        _ffmpeg = ffmpeg;
        _ffmpegLocator = ffmpegLocator;
        _fileSystem = fileSystem;
        _logger = logger;
        _parallelism = new SemaphoreSlim(options.Parallelism, options.Parallelism);
    }

    /// <summary>Makes sure the thumbnail exists. Returns false if it cannot be rendered.</summary>
    public async Task<bool> EnsureAsync(ThumbnailRequest request)
    {
        if (_fileSystem.FileExists(request.TargetPath))
        {
            return true;
        }

        var generation = _inFlight.GetOrAdd(request.TargetPath, _ => new Lazy<Task<bool>>(() => GenerateAsync(request)));
        try
        {
            return await generation.Value;
        }
        finally
        {
            _inFlight.TryRemove(new KeyValuePair<string, Lazy<Task<bool>>>(request.TargetPath, generation));
        }
    }

    private async Task<bool> GenerateAsync(ThumbnailRequest request)
    {
        await _parallelism.WaitAsync();
        var tempPath = $"{request.TargetPath}.{Guid.NewGuid():N}.tmp";
        try
        {
            if (_fileSystem.FileExists(request.TargetPath))
            {
                return true;
            }

            _fileSystem.CreateDirectory(Path.GetDirectoryName(request.TargetPath)!);
            if (!await RenderAsync(request, tempPath))
            {
                return false;
            }

            try
            {
                _fileSystem.MoveFile(tempPath, request.TargetPath, overwrite: false);
            }
            catch (IOException) when (_fileSystem.FileExists(request.TargetPath))
            {
                // Another process put it into place meanwhile.
            }

            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception or TimeoutException or InvalidOperationException)
        {
            _logger.LogWarning("Could not create the thumbnail {Target}: {Error}", request.TargetPath, exception.Message);
            return false;
        }
        finally
        {
            _fileSystem.TryDeleteFile(tempPath);
            _parallelism.Release();
        }
    }

    private async Task<bool> RenderAsync(ThumbnailRequest request, string tempPath)
    {
        var spec = ThumbnailSpec.For(request.Size);
        if (request.FileType.ThumbnailRenderer == ThumbnailRenderer.SystemDrawing
            && await Task.Run(() => _gdi.TryRender(request.SourcePath, tempPath, spec, request.Orientation)))
        {
            return true;
        }

        if (!_ffmpegLocator.IsAvailable)
        {
            return false;
        }

        TimeSpan? seek = null;
        if (request.FileType.MediaType == MediaType.Video)
        {
            var duration = await _ffmpeg.ProbeDurationAsync(request.SourcePath);
            seek = duration.HasValue ? duration.Value * 0.1 : null;
        }

        return await _ffmpeg.ExtractFrameAsync(request.SourcePath, tempPath, seek, spec);
    }
}
