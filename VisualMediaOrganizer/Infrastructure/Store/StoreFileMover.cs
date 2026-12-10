using Microsoft.Extensions.Logging;
using VisualMediaOrganizer.Domain.Store;
using VisualMediaOrganizer.Infrastructure.FileSystem;

namespace VisualMediaOrganizer.Infrastructure.Store;

/// <summary>
/// The file operations inside the media store: moves and folder renames (with short retries for briefly locked files),
/// deletes and empty-folder removal. Empty parent folders left behind in library/ and trash/ are removed.
/// </summary>
public sealed class StoreFileMover
{
    private readonly MediaStorePaths _paths;
    private readonly IFileSystem _fileSystem;
    private readonly EmptyFolderCleaner _cleaner;
    private readonly StoreRetryPolicy _retryPolicy;
    private readonly ILogger<StoreFileMover> _logger;

    public StoreFileMover(
        MediaStorePaths paths,
        IFileSystem fileSystem,
        EmptyFolderCleaner cleaner,
        StoreRetryPolicy retryPolicy,
        ILogger<StoreFileMover> logger)
    {
        _paths = paths;
        _fileSystem = fileSystem;
        _cleaner = cleaner;
        _retryPolicy = retryPolicy;
        _logger = logger;
    }

    /// <summary>Performs the move. Returns false if there was nothing to do; throws if the move is not possible.</summary>
    public bool Move(StoreMove move)
    {
        return WithRetries(move, () => move.Kind == StoreMoveKind.File ? MoveFile(move) : RenameFolder(move));
    }

    /// <summary>Undoes a move that was performed.</summary>
    public void MoveBack(StoreMove move)
    {
        Move(move.Inverse());
    }

    /// <summary>True if the target exists and the source does not, i.e. the move was performed on disk.</summary>
    public bool IsAtTargetOnly(StoreMove move)
    {
        var from = _paths.ToAbsolute(move.FromPath);
        var to = _paths.ToAbsolute(move.ToPath);
        return move.Kind == StoreMoveKind.File
            ? _fileSystem.FileExists(to) && !_fileSystem.FileExists(from)
            : _fileSystem.DirectoryExists(to) && !_fileSystem.DirectoryExists(from);
    }

    /// <summary>Deletes a file (a missing file counts as deleted). Returns false and logs if it could not be deleted.</summary>
    public bool DeleteFile(string relativePath)
    {
        var path = _paths.ToAbsolute(relativePath);
        try
        {
            WithRetries(null, () =>
            {
                _fileSystem.DeleteFile(path);
                return true;
            });
            _cleaner.RemoveEmptyParents(path);
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning("Could not delete {Path}: {Error}", relativePath, exception.Message);
            return false;
        }
    }

    /// <summary>Removes the folder if it is empty, and its empty parents. A folder that is not empty is kept.</summary>
    public void RemoveFolderIfEmpty(string relativePath)
    {
        if (!_cleaner.RemoveFolderIfEmpty(_paths.ToAbsolute(relativePath)))
        {
            _logger.LogInformation("Folder {Folder} is not empty and was kept", relativePath);
        }
    }

    private bool MoveFile(StoreMove move)
    {
        var from = _paths.ToAbsolute(move.FromPath);
        var to = _paths.ToAbsolute(move.ToPath);
        if (string.Equals(from, to, StringComparison.Ordinal))
        {
            return false;
        }

        var caseOnlyChange = string.Equals(from, to, StringComparison.OrdinalIgnoreCase);
        if (!_fileSystem.FileExists(from))
        {
            throw new FileNotFoundException($"The file '{move.FromPath}' does not exist.");
        }

        if (!caseOnlyChange && _fileSystem.FileExists(to))
        {
            throw new IOException($"The target file '{move.ToPath}' already exists.");
        }

        _fileSystem.CreateDirectory(Path.GetDirectoryName(to)!);
        _fileSystem.MoveFile(from, to);
        if (!caseOnlyChange)
        {
            _cleaner.RemoveEmptyParents(from);
        }

        return true;
    }

    /// <summary>A missing source folder means there is nothing to rename. An empty target folder is removed first.</summary>
    private bool RenameFolder(StoreMove move)
    {
        var from = _paths.ToAbsolute(move.FromPath);
        var to = _paths.ToAbsolute(move.ToPath);
        if (string.Equals(from, to, StringComparison.Ordinal) || !_fileSystem.DirectoryExists(from))
        {
            return false;
        }

        if (string.Equals(from, to, StringComparison.OrdinalIgnoreCase))
        {
            // Case-only rename: go through a temporary name.
            var temp = $"{from}.renaming-{Guid.NewGuid():N}";
            _fileSystem.MoveDirectory(from, temp);
            _fileSystem.MoveDirectory(temp, to);
            return true;
        }

        if (_fileSystem.DirectoryExists(to))
        {
            if (_fileSystem.HasEntries(to))
            {
                throw new IOException($"The target folder '{move.ToPath}' exists and is not empty.");
            }

            _fileSystem.DeleteDirectory(to);
        }

        _fileSystem.CreateDirectory(Path.GetDirectoryName(to)!);
        _fileSystem.MoveDirectory(from, to);
        _cleaner.RemoveEmptyParents(from);
        return true;
    }

    /// <summary>Retries IO failures (a locked file); a missing file or folder fails at once.</summary>
    private bool WithRetries(StoreMove? move, Func<bool> operation)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return operation();
            }
            catch (Exception exception) when (IsTransient(exception) && attempt < _retryPolicy.MaxAttempts)
            {
                _logger.LogWarning(
                    "Store file operation {Kind} {From} -> {To} failed, attempt {Attempt}/{Max}: {Error}",
                    move?.Kind, move?.FromPath, move?.ToPath, attempt, _retryPolicy.MaxAttempts, exception.Message);
                Thread.Sleep(_retryPolicy.DelayAfterAttempt(attempt));
            }
        }
    }

    private static bool IsTransient(Exception exception)
    {
        return exception is UnauthorizedAccessException
            || (exception is IOException && exception is not FileNotFoundException and not DirectoryNotFoundException);
    }
}
