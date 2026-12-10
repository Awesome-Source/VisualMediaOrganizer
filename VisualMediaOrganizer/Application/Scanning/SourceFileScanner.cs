using System.Collections.Concurrent;
using VisualMediaOrganizer.Domain.Media;
using VisualMediaOrganizer.Domain.Staging;
using VisualMediaOrganizer.Infrastructure.FileSystem;
using VisualMediaOrganizer.Infrastructure.Jobs;

namespace VisualMediaOrganizer.Application.Scanning;

/// <summary>
/// Hashes every source file (streaming, bounded parallelism, no cache) and reads its metadata and orientation.
/// Files with too long names and unreadable files become warnings and are not staged.
/// </summary>
public sealed class SourceFileScanner
{
    private readonly FileHasher _hasher;
    private readonly FileMetadataReader _metadataReader;
    private readonly OrientationReader _orientationReader;
    private readonly ScanOptions _options;

    public SourceFileScanner(FileHasher hasher, FileMetadataReader metadataReader, OrientationReader orientationReader, ScanOptions options)
    {
        _hasher = hasher;
        _metadataReader = metadataReader;
        _orientationReader = orientationReader;
        _options = options;
    }

    public async Task<(List<ScannedFile> Files, List<StagingWarning> Warnings)> ScanAsync(
        IReadOnlyList<string> paths,
        JobProgressTracker progress,
        CancellationToken cancellationToken)
    {
        var files = new ConcurrentBag<ScannedFile>();
        var warnings = new ConcurrentBag<StagingWarning>();
        var parallelOptions = new ParallelOptions
        {
            MaxDegreeOfParallelism = _options.Parallelism,
            CancellationToken = cancellationToken,
        };

        await Parallel.ForEachAsync(paths, parallelOptions, async (path, token) =>
        {
            try
            {
                var file = await ScanFileAsync(path, warnings, token);
                if (file != null)
                {
                    files.Add(file);
                }
            }
            finally
            {
                progress.Advance(path);
            }
        });

        return (files.ToList(), warnings.ToList());
    }

    private async Task<ScannedFile?> ScanFileAsync(string path, ConcurrentBag<StagingWarning> warnings, CancellationToken cancellationToken)
    {
        if (Path.GetFileName(path).Length > ScanOptions.MaxFileNameLength || path.Length >= ScanOptions.MaxPathLength)
        {
            warnings.Add(StagingWarning.NameTooLong(path));
            return null;
        }

        if (!FileTypeRegistry.TryGetByPath(path, out var fileType))
        {
            return null;
        }

        try
        {
            var metadata = _metadataReader.Read(path);
            var sha256 = await _hasher.HashAsync(path, cancellationToken);
            var orientation = fileType.SupportsOrientation ? _orientationReader.Read(path) : null;
            return new ScannedFile(path, sha256, metadata.Size, metadata.CreatedUtc, metadata.ModifiedUtc, orientation, fileType);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            warnings.Add(StagingWarning.Unreadable(path, exception.Message));
            return null;
        }
    }
}
