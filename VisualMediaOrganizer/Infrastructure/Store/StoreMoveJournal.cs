using System.Text.Json;
using System.Text.Json.Serialization;
using VisualMediaOrganizer.Domain.Store;
using VisualMediaOrganizer.Infrastructure.FileSystem;

namespace VisualMediaOrganizer.Infrastructure.Store;

/// <summary>
/// The moves of the library action in progress, written to the media store before the first file moves and deleted
/// once the action's transaction has committed (or its moves were undone). A journal found at startup means the app
/// stopped in between; the startup recovery then moves back what the DB never committed.
/// </summary>
public sealed class StoreMoveJournal
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly MediaStorePaths _paths;
    private readonly IFileSystem _fileSystem;

    public StoreMoveJournal(MediaStorePaths paths, IFileSystem fileSystem)
    {
        _paths = paths;
        _fileSystem = fileSystem;
    }

    public bool Exists => _fileSystem.FileExists(_paths.StoreMoveJournal);

    /// <summary>Writes the journal atomically: to a temp file first, then renamed into place.</summary>
    public void Write(IReadOnlyList<StoreMove> moves)
    {
        var tempPath = _paths.StoreMoveJournal + ".tmp";
        _fileSystem.DeleteFile(tempPath);
        using (var stream = _fileSystem.CreateNew(tempPath))
        {
            JsonSerializer.Serialize(stream, moves, JsonOptions);
        }

        _fileSystem.MoveFile(tempPath, _paths.StoreMoveJournal, overwrite: true);
    }

    /// <summary>The moves of an unfinished action, or null if there is no journal.</summary>
    public IReadOnlyList<StoreMove>? TryRead()
    {
        if (!Exists)
        {
            return null;
        }

        using var stream = _fileSystem.OpenRead(_paths.StoreMoveJournal);
        return JsonSerializer.Deserialize<List<StoreMove>>(stream, JsonOptions) ?? [];
    }

    public void Delete()
    {
        _fileSystem.DeleteFile(_paths.StoreMoveJournal);
    }
}
