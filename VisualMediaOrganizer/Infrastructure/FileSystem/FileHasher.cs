using System.Security.Cryptography;

namespace VisualMediaOrganizer.Infrastructure.FileSystem;

/// <summary>Computes the SHA-256 of a file by streaming it. Returns lower-case hex.</summary>
public sealed class FileHasher
{
    private readonly IFileSystem _fileSystem;

    public FileHasher(IFileSystem fileSystem)
    {
        _fileSystem = fileSystem;
    }

    public async Task<string> HashAsync(string path, CancellationToken cancellationToken)
    {
        await using var stream = _fileSystem.OpenRead(path);
        var hash = await SHA256.HashDataAsync(stream, cancellationToken);
        return Convert.ToHexStringLower(hash);
    }
}
