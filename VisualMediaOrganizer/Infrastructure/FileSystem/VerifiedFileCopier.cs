using System.Security.Cryptography;

namespace VisualMediaOrganizer.Infrastructure.FileSystem;

public enum CopyOutcome
{
    Ok,
    SourceUnavailable,
    SourceChanged,
    Failed
}

public sealed record CopyResult(CopyOutcome Outcome, string? Error)
{
    public static CopyResult Ok { get; } = new(CopyOutcome.Ok, null);
}

/// <summary>
/// Copies a source file to a temp file next to the target, verifies the copy's SHA-256 against the expected hash,
/// preserves the creation and modification times and renames the temp file into place atomically.
/// The source is only read, never modified.
/// </summary>
public sealed class VerifiedFileCopier
{
    public const string SourceChangedMessage = "source changed since scan";
    private const int BufferSize = 1024 * 1024;

    private readonly IFileSystem _fileSystem;

    public VerifiedFileCopier(IFileSystem fileSystem)
    {
        _fileSystem = fileSystem;
    }

    public async Task<CopyResult> CopyAsync(string sourcePath, string targetPath, string tempPath, string expectedSha256)
    {
        try
        {
            _fileSystem.CreateDirectory(Path.GetDirectoryName(targetPath)!);
        }
        catch (PathTooLongException exception)
        {
            return new CopyResult(CopyOutcome.Failed, $"target path too long: {exception.Message}");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return new CopyResult(CopyOutcome.Failed, exception.Message);
        }

        Stream? source = null;
        DateTime sourceCreatedUtc;
        DateTime sourceModifiedUtc;
        try
        {
            source = _fileSystem.OpenRead(sourcePath);
            sourceCreatedUtc = _fileSystem.GetCreationTimeUtc(sourcePath);
            sourceModifiedUtc = _fileSystem.GetLastWriteTimeUtc(sourcePath);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            source?.Dispose();
            return new CopyResult(CopyOutcome.SourceUnavailable, $"source unavailable: {exception.Message}");
        }

        try
        {
            string actualSha256;
            await using (source)
            await using (var target = _fileSystem.CreateNew(tempPath))
            {
                actualSha256 = await CopyAndHashAsync(source, target);
            }

            if (!string.Equals(actualSha256, expectedSha256, StringComparison.OrdinalIgnoreCase))
            {
                _fileSystem.TryDeleteFile(tempPath);
                return new CopyResult(CopyOutcome.SourceChanged, SourceChangedMessage);
            }

            _fileSystem.SetCreationTimeUtc(tempPath, sourceCreatedUtc);
            _fileSystem.SetLastWriteTimeUtc(tempPath, sourceModifiedUtc);
            _fileSystem.MoveFile(tempPath, targetPath, overwrite: false);
            return CopyResult.Ok;
        }
        catch (PathTooLongException exception)
        {
            _fileSystem.TryDeleteFile(tempPath);
            return new CopyResult(CopyOutcome.Failed, $"target path too long: {exception.Message}");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            _fileSystem.TryDeleteFile(tempPath);
            return new CopyResult(CopyOutcome.Failed, exception.Message);
        }
    }

    private static async Task<string> CopyAndHashAsync(Stream source, Stream target)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer = new byte[BufferSize];
        int read;
        while ((read = await source.ReadAsync(buffer)) > 0)
        {
            hash.AppendData(buffer, 0, read);
            await target.WriteAsync(buffer.AsMemory(0, read));
        }

        return Convert.ToHexStringLower(hash.GetHashAndReset());
    }
}
