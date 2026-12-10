using Microsoft.Extensions.Logging;
using VisualMediaOrganizer.Domain.Store;

namespace VisualMediaOrganizer.Infrastructure.Store;

/// <summary>
/// Carries out the <see cref="StoreChanges"/> of a library action around its DB transaction:
/// <see cref="Apply"/> moves the files at the end of the transaction (journaled), <see cref="Revert"/> undoes them when
/// the commit fails, and <see cref="Finish"/> runs the deletes after the commit.
/// </summary>
public sealed class StoreChangeExecutor
{
    public const string UnrepairedMoves =
        "An earlier file move in the media store could not be undone. Restart the app to repair it before moving files again.";

    private readonly StoreFileMover _mover;
    private readonly StoreMoveJournal _journal;
    private readonly ILogger<StoreChangeExecutor> _logger;

    public StoreChangeExecutor(StoreFileMover mover, StoreMoveJournal journal, ILogger<StoreChangeExecutor> logger)
    {
        _mover = mover;
        _journal = journal;
        _logger = logger;
    }

    /// <summary>
    /// Performs the moves in order and returns those that changed the disk. If one fails, the performed moves are
    /// undone and a <see cref="StoreMoveFailedException"/> is thrown, so the caller's transaction rolls back.
    /// </summary>
    public IReadOnlyList<StoreMove> Apply(StoreChanges changes)
    {
        if (changes.Moves.Count == 0)
        {
            return [];
        }

        if (_journal.Exists)
        {
            // A move that could not be undone is still recorded; the startup recovery repairs it.
            throw new StoreMoveFailedException(UnrepairedMoves);
        }

        _journal.Write(changes.Moves);
        var performed = new List<StoreMove>();
        foreach (var move in changes.Moves)
        {
            try
            {
                if (_mover.Move(move))
                {
                    performed.Add(move);
                }
            }
            catch (Exception exception)
            {
                _logger.LogWarning("Moving {From} -> {To} failed, undoing the action: {Error}", move.FromPath, move.ToPath, exception.Message);
                Revert(performed);
                throw new StoreMoveFailedException(move, exception);
            }
        }

        return performed;
    }

    /// <summary>Undoes performed moves, newest first (best effort), and removes the journal.</summary>
    public void Revert(IReadOnlyList<StoreMove> performed)
    {
        var allReverted = true;
        for (var i = performed.Count - 1; i >= 0; i--)
        {
            try
            {
                _mover.MoveBack(performed[i]);
            }
            catch (Exception exception)
            {
                allReverted = false;
                _logger.LogError(exception, "Could not move {To} back to {From}", performed[i].ToPath, performed[i].FromPath);
            }
        }

        if (allReverted)
        {
            _journal.Delete();
        }
        else
        {
            _logger.LogError("Some moves could not be undone; the move journal is kept for the next start");
        }
    }

    /// <summary>After the commit: removes the journal, then deletes files and empty folders (best effort).</summary>
    public void Finish(StoreChanges changes)
    {
        if (changes.Moves.Count > 0)
        {
            _journal.Delete();
        }

        foreach (var path in changes.FilesToDelete)
        {
            _mover.DeleteFile(path);
        }

        foreach (var folder in changes.FoldersToRemove)
        {
            try
            {
                _mover.RemoveFolderIfEmpty(folder);
            }
            catch (Exception exception)
            {
                _logger.LogWarning(exception, "Could not remove the empty folder {Folder}", folder);
            }
        }
    }
}
