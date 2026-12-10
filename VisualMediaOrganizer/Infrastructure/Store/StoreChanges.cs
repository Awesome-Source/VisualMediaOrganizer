using VisualMediaOrganizer.Domain.Store;

namespace VisualMediaOrganizer.Infrastructure.Store;

/// <summary>
/// The file changes of one library action, collected while its DB transaction runs. Moves run at the end of the
/// transaction (undone if it fails); deletes and folder removals run only after the commit, best effort.
/// Paths are relative to the media store.
/// </summary>
public sealed class StoreChanges
{
    private readonly List<StoreMove> _moves = [];
    private readonly List<string> _filesToDelete = [];
    private readonly List<string> _foldersToRemove = [];

    public IReadOnlyList<StoreMove> Moves => _moves;
    public IReadOnlyList<string> FilesToDelete => _filesToDelete;
    public IReadOnlyList<string> FoldersToRemove => _foldersToRemove;

    public void MoveFile(string fromPath, string toPath)
    {
        _moves.Add(new StoreMove(StoreMoveKind.File, fromPath, toPath));
    }

    public void RenameFolder(string fromPath, string toPath)
    {
        _moves.Add(new StoreMove(StoreMoveKind.Folder, fromPath, toPath));
    }

    public void DeleteFileAfterCommit(string path)
    {
        _filesToDelete.Add(path);
    }

    /// <summary>Removes the folder after the commit if it is empty.</summary>
    public void RemoveFolderAfterCommit(string path)
    {
        _foldersToRemove.Add(path);
    }
}
