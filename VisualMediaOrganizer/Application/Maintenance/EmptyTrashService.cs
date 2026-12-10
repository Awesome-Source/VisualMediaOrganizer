using VisualMediaOrganizer.Application.Guards;
using VisualMediaOrganizer.Infrastructure.Database;
using VisualMediaOrganizer.Infrastructure.Database.Repositories;
using VisualMediaOrganizer.Infrastructure.Jobs;
using VisualMediaOrganizer.Infrastructure.Store;

namespace VisualMediaOrganizer.Application.Maintenance;

/// <param name="Count">Files deleted from the trash.</param>
/// <param name="FailedCount">Files that could not be deleted; they stay in the trash.</param>
public sealed record EmptyTrashResult(int Count, int FailedCount);

/// <summary>
/// Empties the trash: the files in trash/ are deleted and the IrrelevantItem rows forget their stored path. The items
/// remain remembered as irrelevant. Works in batches, each in its own write transaction, so a collection rename never
/// runs in the middle of a batch. A file that cannot be deleted keeps its path and is reported.
/// </summary>
public sealed class EmptyTrashService
{
    private const int BatchSize = 500;

    private readonly JobCoordinator _coordinator;
    private readonly GuardService _guard;
    private readonly IDatabaseAccessorFactory _accessorFactory;
    private readonly IrrelevantItemRepository _irrelevantItems;
    private readonly StoreFileMover _mover;

    public EmptyTrashService(
        JobCoordinator coordinator,
        GuardService guard,
        IDatabaseAccessorFactory accessorFactory,
        IrrelevantItemRepository irrelevantItems,
        StoreFileMover mover)
    {
        _coordinator = coordinator;
        _guard = guard;
        _accessorFactory = accessorFactory;
        _irrelevantItems = irrelevantItems;
        _mover = mover;
    }

    public EmptyTrashResult EmptyTrash()
    {
        using var lease = _coordinator.EnterAction(_guard.EnsureCanRunMaintenance);
        using var accessor = _accessorFactory.Create();
        var deleted = 0;
        var failed = 0;
        var afterId = 0;

        while (true)
        {
            var batchSize = accessor.ExecuteInTransaction(tx =>
            {
                var batch = _irrelevantItems.GetTrashedBatch(tx, afterId, BatchSize);
                foreach (var (id, storedPath) in batch)
                {
                    if (_mover.DeleteFile(storedPath))
                    {
                        _irrelevantItems.ClearTrashPath(tx, id);
                        deleted++;
                    }
                    else
                    {
                        failed++;
                    }

                    afterId = id;
                }

                return batch.Count;
            });

            if (batchSize < BatchSize)
            {
                return new EmptyTrashResult(deleted, failed);
            }
        }
    }
}
