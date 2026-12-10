using Microsoft.Extensions.Logging;
using VisualMediaOrganizer.Application.Guards;
using VisualMediaOrganizer.Domain.Common;
using VisualMediaOrganizer.Domain.Jobs;
using VisualMediaOrganizer.Infrastructure.Database;
using VisualMediaOrganizer.Infrastructure.Database.Repositories;
using VisualMediaOrganizer.Infrastructure.Jobs;

namespace VisualMediaOrganizer.Application.Staging;

/// <summary>Cancels and discards the pending import.</summary>
public sealed class PendingImportService
{
    private readonly JobCoordinator _coordinator;
    private readonly GuardService _guard;
    private readonly IDatabaseAccessorFactory _accessorFactory;
    private readonly PendingImportRepository _pendingImports;
    private readonly PendingImportDiscarder _discarder;
    private readonly ILogger<PendingImportService> _logger;

    public PendingImportService(
        JobCoordinator coordinator,
        GuardService guard,
        IDatabaseAccessorFactory accessorFactory,
        PendingImportRepository pendingImports,
        PendingImportDiscarder discarder,
        ILogger<PendingImportService> logger)
    {
        _coordinator = coordinator;
        _guard = guard;
        _accessorFactory = accessorFactory;
        _pendingImports = pendingImports;
        _discarder = discarder;
        _logger = logger;
    }

    /// <summary>
    /// Discards the pending import and its staging data. While a scan runs, the scan is cancelled instead
    /// (it discards the pending import itself). Blocked while an import completion runs.
    /// </summary>
    public void Cancel()
    {
        var runningScan = _coordinator.RunningJobs.FirstOrDefault(j => j.Kind == JobKind.Scan);
        if (runningScan != null)
        {
            _coordinator.Cancel(runningScan.JobId);
            return;
        }

        using (_coordinator.EnterAction(_guard.EnsureCanEditStaging))
        using (var accessor = _accessorFactory.Create())
        {
            if (!accessor.ExecuteInReadTransaction(_pendingImports.Exists))
            {
                throw new NotFoundException(StagingActionScope.NoPendingImport);
            }

            _discarder.Discard(accessor);
        }

        _logger.LogInformation("The pending import was cancelled");
    }
}
