using VisualMediaOrganizer.Application.Importing;
using VisualMediaOrganizer.Application.Scanning;
using VisualMediaOrganizer.Domain.Media;
using VisualMediaOrganizer.Domain.Staging;
using VisualMediaOrganizer.Infrastructure.Database.Repositories;

namespace VisualMediaOrganizer.Tests.TestSupport;

/// <summary>Scan and import helpers for tests.</summary>
public static class ImportSteps
{
    public static async Task<int> ScanAsync(this TestMediaStore store, string rootPath, bool prestructured = false)
    {
        var start = store.Get<ScanService>().Start(rootPath, prestructured);
        await start.Completion;
        return start.JobId;
    }

    public static async Task<int> CompleteImportAsync(this TestMediaStore store)
    {
        var start = store.Get<ImportCompletionService>().Start();
        await start.Completion;
        return start.JobId;
    }

    public static List<StagedItem> StagedItems(this TestMediaStore store)
    {
        return store.Read(tx => tx.ExecuteQuery("SELECT * FROM StagedItem ORDER BY Id", StagedItemRepository.Map));
    }

    public static StagedItem Staged(this TestMediaStore store, string fileName)
    {
        return store.StagedItems().Single(i => i.File.FileName == fileName);
    }

    public static List<MediaItem> MediaItems(this TestMediaStore store)
    {
        return store.Read(tx => tx.ExecuteQuery("SELECT * FROM MediaItem ORDER BY Id", MediaItemRepository.Map));
    }

    public static List<IrrelevantItem> IrrelevantItems(this TestMediaStore store)
    {
        return store.Read(tx => tx.ExecuteQuery("SELECT * FROM IrrelevantItem ORDER BY Id", IrrelevantItemRepository.Map));
    }

    public static PendingImport? GetPendingImport(this TestMediaStore store)
    {
        return store.Read(tx => store.Get<PendingImportRepository>().Get(tx));
    }

    /// <summary>
    /// Builds the source folder of the acceptance scenario: 2023/Holiday Italy/ with 25 jpgs, 2023/random.jpg,
    /// a video at the root and a jpg with a file name longer than 100 characters. All contents differ.
    /// </summary>
    public static string CreateAcceptanceSource(this TestMediaStore store, bool includeLongName = true)
    {
        var root = Path.Combine(store.SourceRoot, "import");
        var holiday = Path.Combine(root, "2023", "Holiday Italy");
        for (var i = 1; i <= 25; i++)
        {
            store.Files.Create(holiday, $"IMG_{i:000}.jpg", TestFiles.Utc(2023, 7, 1 + (i % 20)));
        }

        store.Files.Create(Path.Combine(root, "2023"), "random.jpg", TestFiles.Utc(2023, 3));
        store.Files.Create(root, "video.mp4", TestFiles.Utc(2023, 8));
        if (includeLongName)
        {
            store.Files.Create(root, new string('x', 101) + ".jpg", TestFiles.Utc(2023, 9));
        }

        return root;
    }
}
