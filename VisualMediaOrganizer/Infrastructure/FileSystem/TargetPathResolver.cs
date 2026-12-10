using VisualMediaOrganizer.Domain.Paths;

namespace VisualMediaOrganizer.Infrastructure.FileSystem;

/// <summary>A resolved target path; <see cref="ReuseExistingFile"/> means identical content is already there.</summary>
public sealed record ResolvedTarget(string RelativePath, bool ReuseExistingFile);

/// <summary>
/// Resolves name collisions in the media store against the stored path keys in the DB and the files on disk
/// (case-insensitive), appending " (2)", " (3)" … before the extension.
/// </summary>
public sealed class TargetPathResolver
{
    private readonly MediaStorePaths _paths;
    private readonly FileHasher _hasher;
    private readonly IFileSystem _fileSystem;

    public TargetPathResolver(MediaStorePaths paths, FileHasher hasher, IFileSystem fileSystem)
    {
        _paths = paths;
        _hasher = hasher;
        _fileSystem = fileSystem;
    }

    /// <summary>Returns the first free relative path in the folder (used for moves, trash and merges).</summary>
    /// <param name="isKeyTaken">Whether a stored path key is already used in the DB.</param>
    public string ResolveFree(string folderRelativePath, string fileName, Func<string, bool> isKeyTaken)
    {
        foreach (var candidate in CollisionNameGenerator.Candidates(fileName))
        {
            var relativePath = Path.Combine(folderRelativePath, candidate);
            if (isKeyTaken(StoredPaths.Key(relativePath)))
            {
                continue;
            }

            var absolutePath = _paths.ToAbsolute(relativePath);
            if (_fileSystem.FileExists(absolutePath) || _fileSystem.DirectoryExists(absolutePath))
            {
                continue;
            }

            return relativePath;
        }

        throw new InvalidOperationException("Unreachable: the candidate sequence is infinite.");
    }

    /// <summary>
    /// Resolves the target of an import copy. A file already on disk with identical content (and no DB entry) is reused.
    /// Hashes existing files, so call it outside of any transaction.
    /// </summary>
    public async Task<ResolvedTarget> ResolveForImportAsync(
        string folderRelativePath,
        string fileName,
        string expectedSha256,
        long expectedSize,
        Func<string, bool> isKeyTaken,
        CancellationToken cancellationToken)
    {
        foreach (var candidate in CollisionNameGenerator.Candidates(fileName))
        {
            var relativePath = Path.Combine(folderRelativePath, candidate);
            if (isKeyTaken(StoredPaths.Key(relativePath)))
            {
                continue;
            }

            var absolutePath = _paths.ToAbsolute(relativePath);
            if (_fileSystem.DirectoryExists(absolutePath))
            {
                continue;
            }

            if (!_fileSystem.FileExists(absolutePath))
            {
                return new ResolvedTarget(relativePath, ReuseExistingFile: false);
            }

            if (_fileSystem.GetFileSize(absolutePath) == expectedSize
                && string.Equals(await _hasher.HashAsync(absolutePath, cancellationToken), expectedSha256, StringComparison.OrdinalIgnoreCase))
            {
                return new ResolvedTarget(relativePath, ReuseExistingFile: true);
            }
        }

        throw new InvalidOperationException("Unreachable: the candidate sequence is infinite.");
    }
}
