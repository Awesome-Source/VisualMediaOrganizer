using VisualMediaOrganizer.Domain.Staging;
using VisualMediaOrganizer.Infrastructure.Database;
using VisualMediaOrganizer.Infrastructure.Database.Repositories;
using VisualMediaOrganizer.Infrastructure.Jobs;

namespace VisualMediaOrganizer.Application.Scanning;

/// <summary>Writes the staged items, their source files and warnings in transactions of about 500 items.</summary>
public sealed class StagingWriter
{
    public const int BatchSize = 500;

    private readonly IDatabaseAccessorFactory _accessorFactory;
    private readonly StagedItemRepository _stagedItems;
    private readonly StagedWarningRepository _warnings;

    public StagingWriter(IDatabaseAccessorFactory accessorFactory, StagedItemRepository stagedItems, StagedWarningRepository warnings)
    {
        _accessorFactory = accessorFactory;
        _stagedItems = stagedItems;
        _warnings = warnings;
    }

    /// <param name="unstagedWarnings">Warnings for files that were not staged (StagedItemId null).</param>
    public void Write(
        int pendingImportId,
        IReadOnlyList<ClassifiedStagedItem> items,
        IReadOnlyCollection<StagingWarning> unstagedWarnings,
        JobProgressTracker progress,
        CancellationToken cancellationToken)
    {
        using var accessor = _accessorFactory.Create();

        foreach (var batch in items.Chunk(BatchSize))
        {
            cancellationToken.ThrowIfCancellationRequested();
            accessor.ExecuteInTransaction(tx =>
            {
                foreach (var classified in batch)
                {
                    var stagedItemId = _stagedItems.Insert(tx, pendingImportId, classified.File, classified.Classification, classified.Item);
                    foreach (var path in classified.Item.SourcePaths)
                    {
                        _stagedItems.InsertSourceFile(tx, stagedItemId, path);
                    }

                    foreach (var warning in classified.Item.Warnings)
                    {
                        _warnings.Insert(tx, pendingImportId, stagedItemId, warning);
                    }
                }
            });

            foreach (var classified in batch)
            {
                progress.Advance(classified.Item.Representative.FullPath);
            }
        }

        foreach (var batch in unstagedWarnings.Chunk(BatchSize))
        {
            cancellationToken.ThrowIfCancellationRequested();
            accessor.ExecuteInTransaction(tx =>
            {
                foreach (var warning in batch)
                {
                    _warnings.Insert(tx, pendingImportId, null, warning);
                }
            });
        }
    }
}
