using Apollo.Core;
using Microsoft.Extensions.Logging;
using VisualMediaOrganizer.Infrastructure.Database.Patches;

namespace VisualMediaOrganizer.Infrastructure.Database;

/// <summary>Enables WAL mode (one-time setup, outside a transaction) and applies all DB patches.</summary>
public sealed class DatabaseSetup
{
    private readonly IDatabaseAccessorFactory _accessorFactory;
    private readonly PatchInfoRepository _patchInfoRepository;
    private readonly ILoggerFactory _loggerFactory;

    public DatabaseSetup(IDatabaseAccessorFactory accessorFactory, PatchInfoRepository patchInfoRepository, ILoggerFactory loggerFactory)
    {
        _accessorFactory = accessorFactory;
        _patchInfoRepository = patchInfoRepository;
        _loggerFactory = loggerFactory;
    }

    public void Run()
    {
        using var accessor = _accessorFactory.Create();
        var initializer = new DatabaseInitializer(accessor, _patchInfoRepository, _loggerFactory.CreateLogger<DatabaseInitializer>());
        initializer.Run(
            PatchCatalog.All(),
            oneTimeSetup: a => a.ExecuteOutsideTransaction("PRAGMA journal_mode=WAL"));
    }
}
