using VisualMediaOrganizer.Application.Recovery;
using VisualMediaOrganizer.Infrastructure.Database;
using VisualMediaOrganizer.Infrastructure.FileSystem;

namespace VisualMediaOrganizer.Startup;

/// <summary>
/// Runs before requests are served: create the media store subfolders,
/// enable WAL and apply the DB patches, then run the startup recovery.
/// </summary>
public sealed class StartupPipeline
{
    private readonly MediaStorePaths _paths;
    private readonly MediaStoreLayout _layout;
    private readonly DatabaseSetup _databaseSetup;
    private readonly StartupRecovery _recovery;
    private readonly ILogger<StartupPipeline> _logger;

    public StartupPipeline(MediaStorePaths paths, MediaStoreLayout layout, DatabaseSetup databaseSetup, StartupRecovery recovery, ILogger<StartupPipeline> logger)
    {
        _paths = paths;
        _layout = layout;
        _databaseSetup = databaseSetup;
        _recovery = recovery;
        _logger = logger;
    }

    public void Run()
    {
        _logger.LogInformation("Media store: {MediaStore}", _paths.Root);
        _layout.Ensure();
        _databaseSetup.Run();
        _recovery.Run();
        _logger.LogInformation("Startup completed; database at {Database}", _paths.DatabaseFile);
    }
}
