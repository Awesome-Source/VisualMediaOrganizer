using VisualMediaOrganizer.Domain.Store;
using VisualMediaOrganizer.Infrastructure.Store;
using VisualMediaOrganizer.Tests.TestSupport;

namespace VisualMediaOrganizer.Tests.Store;

[TestClass]
public sealed class StoreFileMoverTests
{
    private TestMediaStore _store = null!;
    private StoreFileMover _mover = null!;

    [TestInitialize]
    public void Initialize()
    {
        _store = new TestMediaStore();
        _mover = _store.Get<StoreFileMover>();
    }

    [TestCleanup]
    public void Cleanup()
    {
        _store.Dispose();
    }

    private static StoreMove File(string from, string to) => new(StoreMoveKind.File, from, to);

    private static StoreMove Folder(string from, string to) => new(StoreMoveKind.Folder, from, to);

    private string CreateStoreFile(string relativePath, string content = "data")
    {
        var absolute = _store.Absolute(relativePath);
        return _store.Files.Create(Path.GetDirectoryName(absolute)!, Path.GetFileName(absolute), content: content);
    }

    private bool StoreFileExists(string relativePath) => _store.FileSystem.FileExists(_store.Absolute(relativePath));

    private bool StoreFolderExists(string relativePath) => _store.FileSystem.DirectoryExists(_store.Absolute(relativePath));

    [TestMethod]
    public void MoveFile_MovesAndRemovesEmptySourceFolders()
    {
        CreateStoreFile(@"library\2023\A\a.jpg");

        Assert.IsTrue(_mover.Move(File(@"library\2023\A\a.jpg", @"library\2023\B\a.jpg")));

        Assert.IsTrue(StoreFileExists(@"library\2023\B\a.jpg"));
        Assert.IsFalse(StoreFolderExists(@"library\2023\A"));
        Assert.IsTrue(_store.FileSystem.DirectoryExists(_store.Paths.Library), "library/ itself is never removed.");
    }

    [TestMethod]
    public void MoveFile_ToTheSamePath_DoesNothing()
    {
        CreateStoreFile(@"library\2023\A\a.jpg");

        Assert.IsFalse(_mover.Move(File(@"library\2023\A\a.jpg", @"library\2023\A\a.jpg")));
        Assert.IsTrue(StoreFileExists(@"library\2023\A\a.jpg"));
    }

    [TestMethod]
    public void MoveFile_WithAMissingSource_Fails()
    {
        AssertEx.Throws<FileNotFoundException>(() => _mover.Move(File(@"library\2023\A\a.jpg", @"library\2023\B\a.jpg")));
    }

    [TestMethod]
    public void MoveFile_DoesNotOverwriteAnotherFile()
    {
        CreateStoreFile(@"library\2023\A\a.jpg");
        CreateStoreFile(@"library\2023\B\a.jpg");

        AssertEx.Throws<IOException>(() => _mover.Move(File(@"library\2023\A\a.jpg", @"library\2023\B\a.jpg")));
        Assert.IsTrue(StoreFileExists(@"library\2023\A\a.jpg"));
    }

    [TestMethod]
    public void MoveFile_OfALockedFile_FailsAfterTheRetries()
    {
        var path = CreateStoreFile(@"library\2023\A\a.jpg");
        _store.FileSystem.Lock(path);

        AssertEx.Throws<IOException>(() => _mover.Move(File(@"library\2023\A\a.jpg", @"library\2023\B\a.jpg")));
        Assert.IsTrue(StoreFileExists(@"library\2023\A\a.jpg"));
    }

    [TestMethod]
    public void MoveBack_UndoesAMove()
    {
        CreateStoreFile(@"library\2023\A\a.jpg");
        var move = File(@"library\2023\A\a.jpg", @"library\2023\B\a.jpg");
        _mover.Move(move);

        _mover.MoveBack(move);

        Assert.IsTrue(StoreFileExists(@"library\2023\A\a.jpg"));
        Assert.IsFalse(StoreFolderExists(@"library\2023\B"));
    }

    [TestMethod]
    public void RenameFolder_ReplacesAnEmptyTarget()
    {
        CreateStoreFile(@"library\2023\Old\a.jpg");
        _store.FileSystem.CreateDirectory(_store.Absolute(@"library\2023\New"));

        Assert.IsTrue(_mover.Move(Folder(@"library\2023\Old", @"library\2023\New")));

        Assert.IsTrue(StoreFileExists(@"library\2023\New\a.jpg"));
        Assert.IsFalse(StoreFolderExists(@"library\2023\Old"));
    }

    [TestMethod]
    public void RenameFolder_WithAMissingSource_DoesNothing()
    {
        Assert.IsFalse(_mover.Move(Folder(@"trash\2023\Old", @"trash\2023\New")));
        Assert.IsFalse(StoreFolderExists(@"trash\2023\New"));
    }

    [TestMethod]
    public void RenameFolder_CaseOnly_Works()
    {
        CreateStoreFile(@"library\2023\italy\a.jpg");

        Assert.IsTrue(_mover.Move(Folder(@"library\2023\italy", @"library\2023\Italy")));

        var names = _store.FileSystem.EnumerateDirectories(_store.Absolute(@"library\2023")).Select(Path.GetFileName).ToList();
        CollectionAssert.AreEqual(new[] { "Italy" }, names);
    }

    [TestMethod]
    public void RenameFolder_RefusesANonEmptyTarget()
    {
        CreateStoreFile(@"library\2023\Old\a.jpg");
        CreateStoreFile(@"library\2023\New\b.jpg");

        AssertEx.Throws<IOException>(() => _mover.Move(Folder(@"library\2023\Old", @"library\2023\New")));
    }

    [TestMethod]
    public void DeleteFile_RemovesEmptyParentsAndTreatsAMissingFileAsDeleted()
    {
        CreateStoreFile(@"trash\2023\A\a.jpg");

        Assert.IsTrue(_mover.DeleteFile(@"trash\2023\A\a.jpg"));
        Assert.IsTrue(_mover.DeleteFile(@"trash\2023\A\a.jpg"));

        Assert.IsFalse(StoreFolderExists(@"trash\2023"));
        Assert.IsTrue(_store.FileSystem.DirectoryExists(_store.Paths.Trash));
    }

    [TestMethod]
    public void DeleteFile_OfALockedFile_ReturnsFalse()
    {
        var path = CreateStoreFile(@"trash\2023\A\a.jpg");
        _store.FileSystem.Lock(path);

        Assert.IsFalse(_mover.DeleteFile(@"trash\2023\A\a.jpg"));
        Assert.IsTrue(StoreFileExists(@"trash\2023\A\a.jpg"));
    }

    [TestMethod]
    public void RemoveFolderIfEmpty_KeepsFoldersWithContent()
    {
        CreateStoreFile(@"library\2023\Full\a.jpg");
        _store.FileSystem.CreateDirectory(_store.Absolute(@"library\2023\Empty"));

        _mover.RemoveFolderIfEmpty(@"library\2023\Full");
        _mover.RemoveFolderIfEmpty(@"library\2023\Empty");
        _mover.RemoveFolderIfEmpty(@"library\2023\Missing");

        Assert.IsTrue(StoreFolderExists(@"library\2023\Full"));
        Assert.IsFalse(StoreFolderExists(@"library\2023\Empty"));
    }

    [TestMethod]
    public void PathsOutsideTheStore_AreRefused()
    {
        AssertEx.Throws<InvalidOperationException>(() => _mover.DeleteFile(@"..\outside.jpg"));
    }
}
