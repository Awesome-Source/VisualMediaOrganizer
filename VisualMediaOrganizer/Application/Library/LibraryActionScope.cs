using Apollo.Core.Interfaces;
using VisualMediaOrganizer.Application.Guards;
using VisualMediaOrganizer.Domain.Store;
using VisualMediaOrganizer.Infrastructure.Database;
using VisualMediaOrganizer.Infrastructure.Jobs;
using VisualMediaOrganizer.Infrastructure.Store;

namespace VisualMediaOrganizer.Application.Library;

/// <summary>
/// Runs a library action: checks the guard and holds an action lease, and runs the work in one immediate transaction.
/// The file moves the work collects run at the end of that transaction: if a move or the commit fails, the moves are
/// undone and nothing changes. Deletes run after the commit.
/// </summary>
public sealed class LibraryActionScope
{
    private readonly JobCoordinator _coordinator;
    private readonly GuardService _guard;
    private readonly IDatabaseAccessorFactory _accessorFactory;
    private readonly StoreChangeExecutor _storeChanges;
    private readonly TimeProvider _timeProvider;

    public LibraryActionScope(
        JobCoordinator coordinator,
        GuardService guard,
        IDatabaseAccessorFactory accessorFactory,
        StoreChangeExecutor storeChanges,
        TimeProvider timeProvider)
    {
        _coordinator = coordinator;
        _guard = guard;
        _accessorFactory = accessorFactory;
        _storeChanges = storeChanges;
        _timeProvider = timeProvider;
    }

    public TimeZoneInfo LocalTimeZone => _timeProvider.LocalTimeZone;

    /// <param name="movesFiles">True for moves, renames, merges and mark-irrelevant.</param>
    /// <param name="work">Receives the transaction, the current UTC time and the file changes to collect.</param>
    public T Run<T>(bool movesFiles, Func<IWithinTransactionExecutor, DateTime, StoreChanges, T> work)
    {
        using var lease = _coordinator.EnterAction(() => _guard.EnsureCanRunLibraryAction(movesFiles));
        using var accessor = _accessorFactory.Create();
        var nowUtc = _timeProvider.GetUtcNow().UtcDateTime;
        var changes = new StoreChanges();
        IReadOnlyList<StoreMove>? performed = null;

        T result;
        try
        {
            result = accessor.ExecuteInTransaction(tx =>
            {
                var value = work(tx, nowUtc, changes);
                performed = _storeChanges.Apply(changes);
                return value;
            });
        }
        catch
        {
            // A failing Apply undoes its own moves; this covers a commit that fails after all moves succeeded.
            if (performed != null && changes.Moves.Count > 0)
            {
                _storeChanges.Revert(performed);
            }

            throw;
        }

        _storeChanges.Finish(changes);
        return result;
    }

    public void Run(bool movesFiles, Action<IWithinTransactionExecutor, DateTime, StoreChanges> work)
    {
        Run<object?>(movesFiles, (tx, now, changes) =>
        {
            work(tx, now, changes);
            return null;
        });
    }

    /// <summary>An action without file changes.</summary>
    public T Run<T>(bool movesFiles, Func<IWithinTransactionExecutor, DateTime, T> work)
    {
        return Run(movesFiles, (tx, now, _) => work(tx, now));
    }

    /// <summary>An action without file changes.</summary>
    public void Run(bool movesFiles, Action<IWithinTransactionExecutor, DateTime> work)
    {
        Run<object?>(movesFiles, (tx, now, _) =>
        {
            work(tx, now);
            return null;
        });
    }

    /// <summary>A read-only look before deciding which guard applies.</summary>
    public T Read<T>(Func<IWithinTransactionExecutor, T> query)
    {
        using var accessor = _accessorFactory.Create();
        return accessor.ExecuteInReadTransaction(query);
    }
}
