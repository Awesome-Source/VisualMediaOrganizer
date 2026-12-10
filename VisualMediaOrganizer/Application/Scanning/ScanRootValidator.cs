using VisualMediaOrganizer.Domain.Common;
using VisualMediaOrganizer.Infrastructure.FileSystem;

namespace VisualMediaOrganizer.Application.Scanning;

/// <summary>Validates the source directory of a scan (spec 5.2).</summary>
public sealed class ScanRootValidator
{
    public const string ContainsMediaStore = "The selected folder contains the media store. Choose a folder outside of it.";
    public const string InsideMediaStore = "The selected folder is inside the media store. Choose a folder outside of it.";

    private readonly MediaStorePaths _paths;
    private readonly IFileSystem _fileSystem;

    public ScanRootValidator(MediaStorePaths paths, IFileSystem fileSystem)
    {
        _paths = paths;
        _fileSystem = fileSystem;
    }

    /// <summary>Returns the normalized absolute path, or throws <see cref="DomainValidationException"/>.</summary>
    public string Validate(string? rootPath)
    {
        if (string.IsNullOrWhiteSpace(rootPath))
        {
            throw new DomainValidationException("Enter the absolute path of the folder to import.");
        }

        var trimmed = rootPath.Trim();
        if (!Path.IsPathFullyQualified(trimmed))
        {
            throw new DomainValidationException("The path must be absolute, for example D:\\Photos\\Import.");
        }

        var fullPath = _fileSystem.GetFullPath(trimmed);
        fullPath = Path.TrimEndingDirectorySeparator(fullPath);

        if (_fileSystem.FileExists(fullPath))
        {
            throw new DomainValidationException("The path points to a file, not to a folder.");
        }

        if (!_fileSystem.DirectoryExists(fullPath))
        {
            throw new DomainValidationException("The folder does not exist.");
        }

        if (_paths.IsInsideStore(fullPath))
        {
            throw new DomainValidationException(InsideMediaStore);
        }

        if (_paths.IsContainedIn(fullPath))
        {
            throw new DomainValidationException(ContainsMediaStore);
        }

        return fullPath;
    }
}
