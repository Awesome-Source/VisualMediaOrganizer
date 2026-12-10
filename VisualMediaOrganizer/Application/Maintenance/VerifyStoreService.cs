using VisualMediaOrganizer.Application.Guards;
using VisualMediaOrganizer.Application.Jobs;
using VisualMediaOrganizer.Domain.Jobs;
using VisualMediaOrganizer.Infrastructure.Database;
using VisualMediaOrganizer.Infrastructure.Database.Repositories;
using VisualMediaOrganizer.Infrastructure.Jobs;

namespace VisualMediaOrganizer.Application.Maintenance;

/// <summary>Starts a store verification as a background job (blocked by the guards of 6.3).</summary>
public sealed class VerifyStoreService
{
    private readonly GuardService _guard;
    private readonly JobCoordinator _coordinator;
    private readonly IDatabaseAccessorFactory _accessorFactory;
    private readonly ImportJobRepository _jobs;
    private readonly VerifyStoreRunner _runner;
    private readonly TimeProvider _timeProvider;

    public VerifyStoreService(
        GuardService guard,
        JobCoordinator coordinator,
        IDatabaseAccessorFactory accessorFactory,
        ImportJobRepository jobs,
        VerifyStoreRunner runner,
        TimeProvider timeProvider)
    {
        _guard = guard;
        _coordinator = coordinator;
        _accessorFactory = accessorFactory;
        _jobs = jobs;
        _runner = runner;
        _timeProvider = timeProvider;
    }

    public JobStart Start()
    {
        var job = _coordinator.Start(JobKind.Verify, _guard.EnsureCanStartVerify, () =>
        {
            using var accessor = _accessorFactory.Create();
            return accessor.ExecuteInTransaction(tx => _jobs.Insert(tx, JobKind.Verify, null, _timeProvider.GetUtcNow().UtcDateTime));
        });

        var completion = Task.Run(() => _runner.RunAsync(job));
        return new JobStart(job.JobId, completion);
    }
}
