using VisualMediaOrganizer.Application.Collections;
using VisualMediaOrganizer.Application.Guards;
using VisualMediaOrganizer.Application.Importing;
using VisualMediaOrganizer.Application.Jobs;
using VisualMediaOrganizer.Application.Library;
using VisualMediaOrganizer.Application.Maintenance;
using VisualMediaOrganizer.Application.Recovery;
using VisualMediaOrganizer.Application.Scanning;
using VisualMediaOrganizer.Application.Settings;
using VisualMediaOrganizer.Application.Staging;
using VisualMediaOrganizer.Application.Tags;
using VisualMediaOrganizer.Application.Thumbnails;
using VisualMediaOrganizer.Domain.Store;
using VisualMediaOrganizer.Infrastructure.Database;
using VisualMediaOrganizer.Infrastructure.Database.Queries;
using VisualMediaOrganizer.Infrastructure.Database.Queries.Media;
using VisualMediaOrganizer.Infrastructure.Database.Queries.Staging;
using VisualMediaOrganizer.Infrastructure.Database.Repositories;
using VisualMediaOrganizer.Infrastructure.FileSystem;
using VisualMediaOrganizer.Infrastructure.Jobs;
using VisualMediaOrganizer.Infrastructure.Store;
using VisualMediaOrganizer.Infrastructure.Thumbnails;

namespace VisualMediaOrganizer.Startup;

/// <summary>Registers all services. Every service is stateless or process-wide, so all are singletons; DB accessors are created per operation.</summary>
public static class ServiceRegistration
{
    /// <param name="ffmpegOptions">The ffmpeg path from config.json; null means ffmpeg is not used.</param>
    public static IServiceCollection AddVisualMediaOrganizer(this IServiceCollection services, string mediaStorePath, FfmpegOptions? ffmpegOptions = null)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton(StoreRetryPolicy.Default);
        services.AddSingleton(ScanOptions.Default);
        services.AddSingleton(ThumbnailOptions.Default);
        services.AddSingleton(ffmpegOptions ?? FfmpegOptions.None);

        AddInfrastructure(services, mediaStorePath);
        AddApplication(services);

        services.AddSingleton<StartupPipeline>();
        return services;
    }

    private static void AddInfrastructure(IServiceCollection services, string mediaStorePath)
    {
        // Media store and database
        services.AddSingleton<IFileSystem, PhysicalFileSystem>();
        services.AddSingleton(sp => new MediaStorePaths(mediaStorePath, sp.GetRequiredService<IFileSystem>()));
        services.AddSingleton<MediaStoreLayout>();
        services.AddSingleton<IMediaStoreDatabase, MediaStoreDatabase>();
        services.AddSingleton<IDatabaseAccessorFactory, DatabaseAccessorFactory>();
        services.AddSingleton<ReadOnlyDatabase>();

        // Read-side queries
        services.AddSingleton<MediaQueryRepository>();
        services.AddSingleton<StagedQueryRepository>();
        services.AddSingleton<TagQueryRepository>();
        services.AddSingleton<CollectionQueryRepository>();
        services.AddSingleton<StatsQueryRepository>();

        // Thumbnails
        services.AddSingleton<FfmpegLocator>();
        services.AddSingleton<FfmpegRunner>();
        services.AddSingleton<GdiThumbnailRenderer>();
        services.AddSingleton<ThumbnailGenerator>();
        services.AddSingleton<PatchInfoRepository>();
        services.AddSingleton<DatabaseSetup>();

        // Repositories
        services.AddSingleton<MediaItemRepository>();
        services.AddSingleton<IrrelevantItemRepository>();
        services.AddSingleton<CollectionRepository>();
        services.AddSingleton<TagRepository>();
        services.AddSingleton<MediaTagRepository>();
        services.AddSingleton<PendingImportRepository>();
        services.AddSingleton<StagedItemRepository>();
        services.AddSingleton<StagedWarningRepository>();
        services.AddSingleton<ImportJobRepository>();
        services.AddSingleton<KnownHashRepository>();

        // File system
        services.AddSingleton<DirectoryWalker>();
        services.AddSingleton<FileHasher>();
        services.AddSingleton<FileMetadataReader>();
        services.AddSingleton<OrientationReader>();
        services.AddSingleton<TargetPathResolver>();
        services.AddSingleton<VerifiedFileCopier>();
        services.AddSingleton<EmptyFolderCleaner>();
        services.AddSingleton<ThumbnailPaths>();
        services.AddSingleton<StagingThumbnailFolder>();

        // Jobs
        services.AddSingleton<JobEventBus>();
        services.AddSingleton<JobCoordinator>();

        // File changes in the media store
        services.AddSingleton<StoreFileMover>();
        services.AddSingleton<StoreMoveJournal>();
        services.AddSingleton<StoreChangeExecutor>();
    }

    private static void AddApplication(IServiceCollection services)
    {
        services.AddSingleton<GuardService>();

        services.AddSingleton<CollectionResolver>();
        services.AddSingleton<CollectionService>();
        services.AddSingleton<TagService>();

        services.AddSingleton<LibraryActionScope>();
        services.AddSingleton<MediaItemRelocator>();
        services.AddSingleton<AssignCollectionService>();
        services.AddSingleton<MarkIrrelevantService>();
        services.AddSingleton<MediaTaggingService>();
        services.AddSingleton<FileTimestampService>();

        services.AddSingleton<StagingActionScope>();
        services.AddSingleton<StagingDecisionService>();
        services.AddSingleton<PendingImportDiscarder>();
        services.AddSingleton<PendingImportService>();

        services.AddSingleton<ScanRootValidator>();
        services.AddSingleton<SourceFileScanner>();
        services.AddSingleton<StagingClassificationStep>();
        services.AddSingleton<StagingWriter>();
        services.AddSingleton<ScanJobRunner>();
        services.AddSingleton<ScanService>();

        services.AddSingleton<IrrelevantDecisionStep>();
        services.AddSingleton<CollectionDecisionStep>();
        services.AddSingleton<ImportCompletionRunner>();
        services.AddSingleton<ImportCompletionService>();

        services.AddSingleton<EmptyTrashService>();
        services.AddSingleton<VerifyStoreRunner>();
        services.AddSingleton<VerifyStoreService>();
        services.AddSingleton<DatabaseBackupService>();
        services.AddSingleton<RebuildThumbnailsService>();
        services.AddSingleton<StoreMoveRecovery>();
        services.AddSingleton<StartupRecovery>();

        services.AddSingleton<ThumbnailService>();
        services.AddSingleton<SettingsService>();
        services.AddSingleton<JobQueryService>();
        services.AddSingleton<PendingImportQueryService>();
        services.AddSingleton<SelectionSummaryService>();
    }
}
