using VisualMediaOrganizer.Domain.Common;
using VisualMediaOrganizer.Domain.Jobs;
using VisualMediaOrganizer.Infrastructure.Database;
using VisualMediaOrganizer.Infrastructure.Database.Repositories;
using VisualMediaOrganizer.Infrastructure.Jobs;

namespace VisualMediaOrganizer.Application.Guards;

/// <summary>
/// Enforces which processes must not overlap (spec 6.3). A blocked request throws
/// <see cref="GuardConflictException"/> with the reason (HTTP 409).
/// </summary>
public sealed class GuardService
{
    public const string ScanRunning = "A scan is running.";
    public const string ImportRunning = "An import is being completed.";
    public const string VerifyRunning = "A store verification is running.";
    public const string PendingImportExists = "A pending import exists. Complete or cancel it before starting a new scan.";

    private readonly JobCoordinator _coordinator;
    private readonly IDatabaseAccessorFactory _accessorFactory;
    private readonly PendingImportRepository _pendingImports;

    public GuardService(
        JobCoordinator coordinator,
        IDatabaseAccessorFactory accessorFactory,
        PendingImportRepository pendingImports)
    {
        _coordinator = coordinator;
        _accessorFactory = accessorFactory;
        _pendingImports = pendingImports;
    }

    public void EnsureCanStartScan()
    {
        BlockIfRunning(JobKind.Scan, ScanRunning);
        BlockIfRunning(JobKind.Import, ImportRunning);

        using var accessor = _accessorFactory.Create();
        if (accessor.ExecuteInReadTransaction(_pendingImports.Exists))
        {
            throw new GuardConflictException(PendingImportExists);
        }
    }

    public void EnsureCanCompleteImport()
    {
        BlockIfRunning(JobKind.Scan, ScanRunning);
        BlockIfRunning(JobKind.Import, ImportRunning);
        BlockIfRunning(JobKind.Verify, VerifyRunning);
    }

    /// <param name="movesFiles">True for moves, renames, merges and mark-irrelevant (also blocked by a verify job).</param>
    public void EnsureCanRunLibraryAction(bool movesFiles)
    {
        BlockIfRunning(JobKind.Import, ImportRunning);
        if (movesFiles)
        {
            BlockIfRunning(JobKind.Verify, VerifyRunning);
        }
    }

    /// <summary>Staging edits (decisions, timestamps) and cancelling the pending import.</summary>
    public void EnsureCanEditStaging()
    {
        BlockIfRunning(JobKind.Import, ImportRunning);
    }

    /// <summary>Empty trash and rebuild thumbnails.</summary>
    public void EnsureCanRunMaintenance()
    {
        BlockIfRunning(JobKind.Scan, ScanRunning);
        BlockIfRunning(JobKind.Import, ImportRunning);
    }

    public void EnsureCanStartVerify()
    {
        BlockIfRunning(JobKind.Verify, VerifyRunning);
        BlockIfRunning(JobKind.Import, ImportRunning);
    }

    private void BlockIfRunning(JobKind kind, string reason)
    {
        if (_coordinator.IsRunning(kind))
        {
            throw new GuardConflictException(reason);
        }
    }
}
