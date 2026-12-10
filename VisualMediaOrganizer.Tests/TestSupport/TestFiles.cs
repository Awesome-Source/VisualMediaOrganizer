using System.Security.Cryptography;
using System.Text;
using VisualMediaOrganizer.Infrastructure.FileSystem;

namespace VisualMediaOrganizer.Tests.TestSupport;

/// <summary>Creates, reads and changes test files (with distinct content and given timestamps) in a file system.</summary>
public sealed class TestFiles
{
    private static int _counter;

    private readonly IFileSystem _fileSystem;

    public TestFiles(IFileSystem fileSystem)
    {
        _fileSystem = fileSystem;
    }

    public static DateTime Utc(int year, int month = 6, int day = 1) => new(year, month, day, 12, 0, 0, DateTimeKind.Utc);

    /// <summary>Creates a file (and its folder); without <paramref name="content"/> the content is unique.</summary>
    public string Create(string directory, string fileName, DateTime? timestampUtc = null, string? content = null)
    {
        var text = content ?? $"content-{Guid.NewGuid():N}-{Interlocked.Increment(ref _counter)}";
        return Create(directory, fileName, Encoding.UTF8.GetBytes(text), timestampUtc);
    }

    /// <summary>Creates a file (and its folder) with the given bytes.</summary>
    public string Create(string directory, string fileName, byte[] content, DateTime? timestampUtc = null)
    {
        _fileSystem.CreateDirectory(directory);
        var path = Path.Combine(directory, fileName);
        Write(path, content);
        if (timestampUtc.HasValue)
        {
            _fileSystem.SetCreationTimeUtc(path, timestampUtc.Value);
            _fileSystem.SetLastWriteTimeUtc(path, timestampUtc.Value);
        }

        return path;
    }

    /// <summary>Replaces the content of an existing file, like a change made outside of the app.</summary>
    public void Overwrite(string path, string content)
    {
        _fileSystem.DeleteFile(path);
        Write(path, Encoding.UTF8.GetBytes(content));
    }

    public byte[] ReadAllBytes(string path)
    {
        using var stream = _fileSystem.OpenRead(path);
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        return buffer.ToArray();
    }

    public string Sha256(string path)
    {
        return Convert.ToHexStringLower(SHA256.HashData(ReadAllBytes(path)));
    }

    private void Write(string path, byte[] content)
    {
        using var stream = _fileSystem.CreateNew(path);
        stream.Write(content);
    }
}
