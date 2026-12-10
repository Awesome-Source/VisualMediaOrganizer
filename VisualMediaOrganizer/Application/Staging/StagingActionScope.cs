using Apollo.Core.Interfaces;
using VisualMediaOrganizer.Application.Guards;
using VisualMediaOrganizer.Domain.Common;
using VisualMediaOrganizer.Domain.Staging;
using VisualMediaOrganizer.Infrastructure.Database;
using VisualMediaOrganizer.Infrastructure.Database.Repositories;
using VisualMediaOrganizer.Infrastructure.Jobs;

namespace VisualMediaOrganizer.Application.Staging;

/// <summary>
/// Runs a staging edit: checks the guard (no import completion running) and holds an action lease,
/// requires a pending import that is ready for review, and runs the work in one immediate transaction.
/// </summary>
public sealed class StagingActionScope
{
    public const string NoPendingImport = "No pending import exists.";
    public const string ScanStillRunning = "The scan is still running.";

    private readonly JobCoordinator _coordinator;
    private readonly GuardService _guard;
    private readonly IDatabaseAccessorFactory _accessorFactory;
    private readonly PendingImportRepository _pendingImports;
    private readonly TimeProvider _timeProvider;

    public StagingActionScope(
        JobCoordinator coordinator,
        GuardService guard,
        IDatabaseAccessorFactory accessorFactory,
        PendingImportRepository pendingImports,
        TimeProvider timeProvider)
    {
        _coordinator = coordinator;
        _guard = guard;
        _accessorFactory = accessorFactory;
        _pendingImports = pendingImports;
        _timeProvider = timeProvider;
    }

    public TimeZoneInfo LocalTimeZone => _timeProvider.LocalTimeZone;

    public T Run<T>(Func<IWithinTransactionExecutor, DateTime, T> work)
    {
        using (_coordinator.EnterAction(_guard.EnsureCanEditStaging))
        using (var accessor = _accessorFactory.Create())
        {
            var nowUtc = _timeProvider.GetUtcNow().UtcDateTime;
            return accessor.ExecuteInTransaction(tx =>
            {
                var pending = _pendingImports.Get(tx) ?? throw new NotFoundException(NoPendingImport);
                if (pending.Status != PendingImportStatus.Ready)
                {
                    throw new GuardConflictException(pending.Status == PendingImportStatus.Scanning ? ScanStillRunning : GuardService.ImportRunning);
                }

                return work(tx, nowUtc);
            });
        }
    }
}
