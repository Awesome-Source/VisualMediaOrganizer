using VisualMediaOrganizer.Application.Recovery;
using VisualMediaOrganizer.Domain.Paths;
using VisualMediaOrganizer.Domain.Store;
using VisualMediaOrganizer.Infrastructure.Database.Repositories;
using VisualMediaOrganizer.Infrastructure.Store;
using VisualMediaOrganizer.Tests.TestSupport;

namespace VisualMediaOrganizer.Tests.Recovery;

/// <summary>The app stopped after the moves of a library action and before (or after) its commit.</summary>
[TestClass]
public sealed class StoreMoveRecoveryTests
{
    [TestMethod]
    public void UncommittedFileMove_IsMovedBack()
    {
        using var store = new TestMediaStore();
        var seeder = new LibrarySeeder(store);
        var id = seeder.AddItem(seeder.Collection(2023, "A"), "a.jpg");
        var move = new StoreMove(StoreMoveKind.File, StoredPaths.LibraryFile(2023, "A", "a.jpg"), StoredPaths.LibraryFile(2023, "B", "a.jpg"));
        SimulateStopAfterMoves(store, move);

        store.Get<StartupRecovery>().Run();

        Assert.IsTrue(store.FileSystem.FileExists(store.Absolute(seeder.Item(id).StoredPath)));
        Assert.IsFalse(store.FileSystem.FileExists(store.Absolute(move.ToPath)));
        Assert.IsFalse(store.Get<StoreMoveJournal>().Exists);
    }

    [TestMethod]
    public void CommittedFileMove_StaysWhereItIs()
    {
        using var store = new TestMediaStore();
        var seeder = new LibrarySeeder(store);
        var target = seeder.Collection(2023, "B");
        var id = seeder.AddItem(seeder.Collection(2023, "A"), "a.jpg");
        var move = new StoreMove(StoreMoveKind.File, StoredPaths.LibraryFile(2023, "A", "a.jpg"), StoredPaths.LibraryFile(2023, "B", "a.jpg"));
        SimulateStopAfterMoves(store, move);
        store.Write(tx => store.Get<MediaItemRepository>().UpdatePlacement(tx, id, 2023, target.Id, move.ToPath, store.Time.GetUtcNow().UtcDateTime));

        store.Get<StartupRecovery>().Run();

        Assert.IsTrue(store.FileSystem.FileExists(store.Absolute(move.ToPath)));
        Assert.IsFalse(store.FileSystem.FileExists(store.Absolute(move.FromPath)));
        Assert.IsFalse(store.Get<StoreMoveJournal>().Exists);
    }

    [TestMethod]
    public void UncommittedFolderRename_IsMovedBack()
    {
        using var store = new TestMediaStore();
        var seeder = new LibrarySeeder(store);
        var id = seeder.AddItem(seeder.Collection(2023, "Old"), "a.jpg");
        var move = new StoreMove(StoreMoveKind.Folder, StoredPaths.LibraryFolder(2023, "Old"), StoredPaths.LibraryFolder(2023, "New"));
        SimulateStopAfterMoves(store, move);

        store.Get<StartupRecovery>().Run();

        Assert.IsTrue(store.FileSystem.FileExists(store.Absolute(seeder.Item(id).StoredPath)));
        Assert.IsFalse(store.FileSystem.DirectoryExists(store.Absolute(move.ToPath)));
        Assert.IsFalse(store.Get<StoreMoveJournal>().Exists);
    }

    [TestMethod]
    public void MovesAreRepairedNewestFirst()
    {
        using var store = new TestMediaStore();
        var seeder = new LibrarySeeder(store);
        var first = seeder.AddItem(seeder.Collection(2023, "A"), "a.jpg");
        var second = seeder.AddItem(seeder.Collection(2023, "C"), "a.jpg", content: "other");
        var moveFirst = new StoreMove(StoreMoveKind.File, StoredPaths.LibraryFile(2023, "A", "a.jpg"), StoredPaths.LibraryFile(2023, "B", "a.jpg"));
        var moveSecond = new StoreMove(StoreMoveKind.File, StoredPaths.LibraryFile(2023, "C", "a.jpg"), StoredPaths.LibraryFile(2023, "B", "a (2).jpg"));
        SimulateStopAfterMoves(store, moveFirst, moveSecond);

        store.Get<StartupRecovery>().Run();

        Assert.IsTrue(store.FileSystem.FileExists(store.Absolute(seeder.Item(first).StoredPath)));
        Assert.IsTrue(store.FileSystem.FileExists(store.Absolute(seeder.Item(second).StoredPath)));
        Assert.IsFalse(store.FileSystem.DirectoryExists(store.Absolute(StoredPaths.LibraryFolder(2023, "B"))));
    }

    [TestMethod]
    public void AMoveThatCannotBeRepaired_KeepsTheJournal()
    {
        using var store = new TestMediaStore();
        var seeder = new LibrarySeeder(store);
        seeder.AddItem(seeder.Collection(2023, "A"), "a.jpg");
        var move = new StoreMove(StoreMoveKind.File, StoredPaths.LibraryFile(2023, "A", "a.jpg"), StoredPaths.LibraryFile(2023, "B", "a.jpg"));
        SimulateStopAfterMoves(store, move);
        store.FileSystem.Lock(store.Absolute(move.ToPath));

        store.Get<StartupRecovery>().Run();

        Assert.IsTrue(store.Get<StoreMoveJournal>().Exists);
    }

    /// <summary>The journal is written and the moves done, but the DB transaction is not committed.</summary>
    private static void SimulateStopAfterMoves(TestMediaStore store, params StoreMove[] moves)
    {
        store.Get<StoreMoveJournal>().Write(moves);
        foreach (var move in moves)
        {
            store.Get<StoreFileMover>().Move(move);
        }
    }
}
