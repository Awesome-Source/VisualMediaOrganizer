using Apollo.Sqlite;
using VisualMediaOrganizer.Domain.Collections;
using VisualMediaOrganizer.Domain.Media;
using VisualMediaOrganizer.Domain.Paths;
using VisualMediaOrganizer.Domain.Staging;
using VisualMediaOrganizer.Infrastructure.Database;
using VisualMediaOrganizer.Infrastructure.Database.Repositories;
using VisualMediaOrganizer.Infrastructure.FileSystem;
using VisualMediaOrganizer.Infrastructure.Store;

namespace VisualMediaOrganizer.Application.Importing;

public sealed record ImportItemOutcome(int StagedItemId, string FileName, bool Succeeded, string? Error, string? SourcePath)
{
    public static ImportItemOutcome Success(StagedItem item, string? sourcePath) => new(item.Id, item.File.FileName, true, null, sourcePath);
    public static ImportItemOutcome Failure(StagedItem item, string error, string? sourcePath) => new(item.Id, item.File.FileName, false, error, sourcePath);
}

/// <summary>
/// Step 5.5.3 for one item: resolve the target, copy hash-verified from the first available source, then in one
/// transaction insert the MediaItem and remove the staged item (and a known-irrelevant item's IrrelevantItem row,
/// whose file in trash/ is deleted after the commit).
/// </summary>
public sealed class CollectionDecisionStep
{
    public const string NoSourceAvailable = "source unavailable: none of the source paths is reachable";

    private readonly IDatabaseAccessorFactory _accessorFactory;
    private readonly StagedItemRepository _stagedItems;
    private readonly CollectionRepository _collections;
    private readonly MediaItemRepository _mediaItems;
    private readonly IrrelevantItemRepository _irrelevantItems;
    private readonly StoreFileMover _mover;
    private readonly TargetPathResolver _targetPathResolver;
    private readonly VerifiedFileCopier _copier;
    private readonly ThumbnailPaths _thumbnails;
    private readonly MediaStorePaths _paths;
    private readonly IFileSystem _fileSystem;
    private readonly TimeProvider _timeProvider;

    public CollectionDecisionStep(
        IDatabaseAccessorFactory accessorFactory,
        StagedItemRepository stagedItems,
        CollectionRepository collections,
        MediaItemRepository mediaItems,
        IrrelevantItemRepository irrelevantItems,
        StoreFileMover mover,
        TargetPathResolver targetPathResolver,
        VerifiedFileCopier copier,
        ThumbnailPaths thumbnails,
        MediaStorePaths paths,
        IFileSystem fileSystem,
        TimeProvider timeProvider)
    {
        _accessorFactory = accessorFactory;
        _stagedItems = stagedItems;
        _collections = collections;
        _mediaItems = mediaItems;
        _irrelevantItems = irrelevantItems;
        _mover = mover;
        _targetPathResolver = targetPathResolver;
        _copier = copier;
        _thumbnails = thumbnails;
        _paths = paths;
        _fileSystem = fileSystem;
        _timeProvider = timeProvider;
    }

    /// <summary>Imports one staged item. Returns null if the item no longer exists.</summary>
    public async Task<ImportItemOutcome?> RunAsync(int stagedItemId, int importJobId)
    {
        using var accessor = _accessorFactory.Create();
        var loaded = accessor.ExecuteInReadTransaction(tx =>
        {
            var item = _stagedItems.GetById(tx, stagedItemId);
            if (item?.CollectionId == null)
            {
                return (LoadedItem?)null;
            }

            return new LoadedItem(item, _stagedItems.GetSourcePaths(tx, item.Id), _collections.GetById(tx, item.CollectionId.Value)!);
        });

        if (loaded == null)
        {
            return null;
        }

        var (item, sources, collection) = loaded;
        var target = await _targetPathResolver.ResolveForImportAsync(
            StoredPaths.LibraryFolder(item.File.Year, collection.Name),
            item.File.FileName,
            item.File.Sha256,
            item.File.FileSize,
            key => accessor.ExecuteInReadTransaction(tx => _mediaItems.StoredPathKeyExists(tx, key)),
            CancellationToken.None);

        string? sourcePath = null;
        if (!target.ReuseExistingFile)
        {
            sourcePath = sources.FirstOrDefault(_fileSystem.FileExists);
            var error = await CopyAsync(accessor, item, sourcePath, target.RelativePath);
            if (error != null)
            {
                accessor.ExecuteInTransaction(tx => _stagedItems.SetImportError(tx, item.Id, error));
                return ImportItemOutcome.Failure(item, error, sourcePath);
            }
        }

        var trashFileToDelete = accessor.ExecuteInTransaction(tx => CommitImport(tx, item, collection, target.RelativePath, importJobId));
        if (trashFileToDelete != null)
        {
            _mover.DeleteFile(trashFileToDelete);
        }

        _thumbnails.ReuseStagedThumbnails(item.File.Sha256);
        return ImportItemOutcome.Success(item, sourcePath);
    }

    /// <summary>Returns an error message, or null when the file was copied and verified.</summary>
    private async Task<string?> CopyAsync(SqliteDataBaseAccessor accessor, StagedItem item, string? sourcePath, string targetRelativePath)
    {
        if (sourcePath == null)
        {
            return NoSourceAvailable;
        }

        var targetPath = _paths.ToAbsolute(targetRelativePath);
        var tempPath = Path.Combine(Path.GetDirectoryName(targetPath)!, $".{Guid.NewGuid():N}.vmo-tmp");
        accessor.ExecuteInTransaction(tx => _stagedItems.SetCopyTempPath(tx, item.Id, tempPath));

        var result = await _copier.CopyAsync(sourcePath, targetPath, tempPath, item.File.Sha256);
        return result.Outcome == CopyOutcome.Ok ? null : result.Error ?? result.Outcome.ToString();
    }

    /// <summary>Returns the trash file of a former irrelevant item, to delete after the commit.</summary>
    private string? CommitImport(Apollo.Core.Interfaces.IWithinTransactionExecutor tx, StagedItem item, Collection collection, string storedPath, int importJobId)
    {
        var now = _timeProvider.GetUtcNow().UtcDateTime;
        _mediaItems.Insert(tx, item.File, collection.Id, storedPath, importJobId, now);
        string? trashFileToDelete = null;

        if (item.Kind == StagedItemKind.KnownIrrelevant)
        {
            var irrelevant = _irrelevantItems.GetBySha(tx, item.File.Sha256);
            if (irrelevant != null)
            {
                trashFileToDelete = irrelevant.StoredPath;
                _irrelevantItems.Delete(tx, irrelevant.Id);
            }
        }

        _stagedItems.Delete(tx, item.Id); // cascades to its source files and warnings
        return trashFileToDelete;
    }

    private sealed record LoadedItem(StagedItem Item, List<string> Sources, Collection Collection);
}
