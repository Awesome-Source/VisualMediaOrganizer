using Apollo.Core.Interfaces;
using Microsoft.Extensions.Logging;
using VisualMediaOrganizer.Domain.Paths;
using VisualMediaOrganizer.Domain.Store;
using VisualMediaOrganizer.Infrastructure.Database;
using VisualMediaOrganizer.Infrastructure.Database.Repositories;
using VisualMediaOrganizer.Infrastructure.Store;

namespace VisualMediaOrganizer.Application.Recovery;

/// <summary>
/// Repairs a library action the app stopped in the middle of: its move journal still exists. The DB decides each
/// move, newest first: if an item still points to the source, the transaction never committed and a file or folder
/// already at its target is moved back. Moves the DB committed stay. The journal is deleted when all moves are repaired;
/// otherwise it is kept so the next start tries again.
/// </summary>
public sealed class StoreMoveRecovery
{
    private readonly StoreMoveJournal _journal;
    private readonly StoreFileMover _mover;
    private readonly MediaItemRepository _mediaItems;
    private readonly IrrelevantItemRepository _irrelevantItems;
    private readonly ILogger<StoreMoveRecovery> _logger;

    public StoreMoveRecovery(
        StoreMoveJournal journal,
        StoreFileMover mover,
        MediaItemRepository mediaItems,
        IrrelevantItemRepository irrelevantItems,
        ILogger<StoreMoveRecovery> logger)
    {
        _journal = journal;
        _mover = mover;
        _mediaItems = mediaItems;
        _irrelevantItems = irrelevantItems;
        _logger = logger;
    }

    public void Run(IDatabaseAccessor accessor)
    {
        var moves = _journal.TryRead();
        if (moves == null)
        {
            return;
        }

        _logger.LogWarning("The app stopped while moving files in the media store; checking {Count} move(s)", moves.Count);
        var allRepaired = true;
        for (var i = moves.Count - 1; i >= 0; i--)
        {
            var move = moves[i];
            try
            {
                if (NeedsMoveBack(accessor, move))
                {
                    _mover.MoveBack(move);
                    _logger.LogWarning("Moved {To} back to {From}", move.ToPath, move.FromPath);
                }
            }
            catch (Exception exception)
            {
                allRepaired = false;
                _logger.LogError(exception, "Could not move {To} back to {From}", move.ToPath, move.FromPath);
            }
        }

        if (allRepaired)
        {
            _journal.Delete();
        }
    }

    /// <summary>True if the DB still points to the source (not committed) and the disk shows the move as done.</summary>
    private bool NeedsMoveBack(IDatabaseAccessor accessor, StoreMove move)
    {
        if (StoredPaths.Key(move.FromPath) == StoredPaths.Key(move.ToPath))
        {
            // A case-only change: both names address the same file on Windows.
            return false;
        }

        var stillAtSource = accessor.ExecuteInReadTransaction(tx => IsReferenced(tx, move));
        return stillAtSource && _mover.IsAtTargetOnly(move);
    }

    private bool IsReferenced(IWithinTransactionExecutor tx, StoreMove move)
    {
        if (move.Kind == StoreMoveKind.Folder)
        {
            return _mediaItems.AnyUnderFolder(tx, move.FromPath) || _irrelevantItems.AnyUnderFolder(tx, move.FromPath);
        }

        var key = StoredPaths.Key(move.FromPath);
        return _mediaItems.StoredPathKeyExists(tx, key) || _irrelevantItems.StoredPathKeyExists(tx, key);
    }
}
