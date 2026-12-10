using Microsoft.Extensions.Logging;
using VisualMediaOrganizer.Domain.Media;
using VisualMediaOrganizer.Domain.Staging;

namespace VisualMediaOrganizer.Infrastructure.FileSystem;

public sealed record WalkResult(IReadOnlyList<string> Files, IReadOnlyList<StagingWarning> Warnings);

/// <summary>
/// Recursively lists the supported files below a root. Inaccessible folders are skipped and reported;
/// junctions and symbolic links to folders are not followed.
/// </summary>
public sealed class DirectoryWalker
{
    private readonly IFileSystem _fileSystem;
    private readonly ILogger<DirectoryWalker> _logger;

    public DirectoryWalker(IFileSystem fileSystem, ILogger<DirectoryWalker> logger)
    {
        _fileSystem = fileSystem;
        _logger = logger;
    }

    public WalkResult Walk(string root, CancellationToken cancellationToken)
    {
        var files = new List<string>();
        var warnings = new List<StagingWarning>();
        var pending = new Stack<string>();
        pending.Push(root);

        while (pending.Count > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var directory = pending.Pop();

            if (!TryList(directory, out var entries, out var accessError))
            {
                _logger.LogWarning("Skipping inaccessible folder {Folder}: {Reason}", directory, accessError);
                warnings.Add(StagingWarning.Inaccessible(directory, accessError));
                continue;
            }

            foreach (var entry in entries)
            {
                if (entry.IsDirectory)
                {
                    if (entry.IsLink)
                    {
                        _logger.LogInformation("Not following junction or symbolic link {Folder}", entry.FullPath);
                        continue;
                    }

                    pending.Push(entry.FullPath);
                }
                else if (FileTypeRegistry.IsSupported(entry.Name))
                {
                    files.Add(entry.FullPath);
                }
            }
        }

        return new WalkResult(files, warnings);
    }

    /// <summary>Lists the folder; false with an error message if it cannot be listed.</summary>
    private bool TryList(string directory, out List<FileSystemEntry> entries, out string error)
    {
        try
        {
            entries = _fileSystem.EnumerateEntries(directory).ToList();
            error = string.Empty;
            return true;
        }
        catch (Exception exception) when (exception is UnauthorizedAccessException or IOException or System.Security.SecurityException)
        {
            entries = [];
            error = exception.Message;
            return false;
        }
    }
}
