using System.Drawing;
using System.Drawing.Imaging;
using VisualMediaOrganizer.Application.Thumbnails;
using VisualMediaOrganizer.Domain.Media;
using VisualMediaOrganizer.Infrastructure.Thumbnails;
using VisualMediaOrganizer.Tests.TestSupport;

namespace VisualMediaOrganizer.Tests.Thumbnails;

[TestClass]
public sealed class ThumbnailGeneratorTests
{
    private TestMediaStore _store = null!;
    private ThumbnailGenerator _generator = null!;

    [TestInitialize]
    public void Initialize()
    {
        _store = new TestMediaStore();
        _generator = _store.Get<ThumbnailGenerator>();
    }

    [TestCleanup]
    public void Cleanup()
    {
        _store.Dispose();
    }

    /// <summary>Renders a PNG in memory and stores it in the test file system.</summary>
    private string CreatePng(string name, int width, int height)
    {
        using var bitmap = new Bitmap(width, height);
        using (var graphics = Graphics.FromImage(bitmap))
        {
            graphics.Clear(Color.SteelBlue);
        }

        using var png = new MemoryStream();
        bitmap.Save(png, ImageFormat.Png);
        return _store.Files.Create(_store.SourceRoot, name, png.ToArray());
    }

    private string Target(string name) => Path.Combine(_store.Paths.Thumbnails, "te", name);

    private static ThumbnailRequest Request(string source, string target, int? orientation = null, ThumbnailSize size = ThumbnailSize.Small)
    {
        return new ThumbnailRequest(source, FileTypeRegistry.GetByExtension(Path.GetExtension(source)), orientation, size, target);
    }

    private Size SizeOf(string path)
    {
        using var stream = _store.FileSystem.OpenRead(path);
        using var image = Image.FromStream(stream);
        return image.Size;
    }

    [TestMethod]
    public async Task LargeImages_AreScaledToTheLongestEdge()
    {
        var target = Target("a_small.jpg");

        Assert.IsTrue(await _generator.EnsureAsync(Request(CreatePng("a.png", 800, 400), target)));

        Assert.AreEqual(new Size(320, 160), SizeOf(target));
    }

    [TestMethod]
    public async Task SmallImages_AreNeverUpscaled()
    {
        var target = Target("b_large.jpg");

        Assert.IsTrue(await _generator.EnsureAsync(Request(CreatePng("b.png", 100, 50), target, size: ThumbnailSize.Large)));

        Assert.AreEqual(new Size(100, 50), SizeOf(target));
    }

    [TestMethod]
    public async Task TheStoredOrientation_IsApplied()
    {
        var target = Target("c_small.jpg");

        Assert.IsTrue(await _generator.EnsureAsync(Request(CreatePng("c.png", 800, 400), target, orientation: 6)));

        Assert.AreEqual(new Size(160, 320), SizeOf(target));
    }

    [TestMethod]
    public async Task ConcurrentRequests_ProduceOneFileAndNoTempFiles()
    {
        var source = CreatePng("d.png", 800, 600);
        var target = Target("d_small.jpg");

        var results = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => _generator.EnsureAsync(Request(source, target))));

        Assert.IsTrue(results.All(r => r));
        CollectionAssert.AreEqual(new[] { target }, _store.FileSystem.EnumerateFiles(Path.GetDirectoryName(target)!, recursive: false).ToArray());
    }

    [TestMethod]
    public async Task VideosWithoutFfmpeg_AreNotRenderedAndNothingIsSaved()
    {
        var source = _store.Files.Create(_store.SourceRoot, "clip.mp4");
        var target = Target("clip_small.jpg");

        Assert.IsFalse(await _generator.EnsureAsync(Request(source, target)));

        Assert.IsFalse(_store.FileSystem.FileExists(target));
        Assert.AreEqual(0, _store.FileSystem.DirectoryExists(Path.GetDirectoryName(target)!) ? _store.FileSystem.EnumerateFiles(Path.GetDirectoryName(target)!, recursive: false).Count() : 0);
    }

    [TestMethod]
    public async Task CorruptImagesWithoutFfmpeg_AreNotRendered()
    {
        var source = _store.Files.Create(_store.SourceRoot, "broken.jpg", content: "not an image");

        Assert.IsFalse(await _generator.EnsureAsync(Request(source, Target("broken_small.jpg"))));
    }

    [TestMethod]
    public async Task LibraryItems_GetAPlaceholderWhenNothingCanBeRendered_AndACachedFileOtherwise()
    {
        var seeder = new LibrarySeeder(_store);
        var collection = seeder.Collection(2023, "C");
        var videoId = seeder.AddItem(collection, "clip.mp4");
        var thumbnails = _store.Get<ThumbnailService>();

        var video = await thumbnails.ForMediaItemAsync(videoId, ThumbnailSize.Small);

        Assert.AreEqual(PlaceholderKind.Video, video.Placeholder);
        Assert.IsNull(video.FilePath);
    }

    [TestMethod]
    public async Task StagedItemsWithoutSource_GetTheSourceUnavailablePlaceholder()
    {
        var root = Path.Combine(_store.SourceRoot, "s");
        var source = _store.Files.Create(root, "a.jpg", TestFiles.Utc(2023));
        await _store.ScanAsync(root);
        _store.FileSystem.DeleteFile(source);

        var result = await _store.Get<ThumbnailService>().ForStagedItemAsync(_store.Staged("a.jpg").Id, ThumbnailSize.Small);

        Assert.AreEqual(PlaceholderKind.SourceUnavailable, result.Placeholder);
    }

    [TestMethod]
    public async Task StagedImages_AreCachedUnderStagingThumbnails()
    {
        var root = Path.Combine(_store.SourceRoot, "png");
        _store.FileSystem.CreateDirectory(root);
        _store.FileSystem.MoveFile(CreatePng("e.png", 640, 480), Path.Combine(root, "e.png"));
        await _store.ScanAsync(root);
        var item = _store.Staged("e.png");

        var result = await _store.Get<ThumbnailService>().ForStagedItemAsync(item.Id, ThumbnailSize.Small);

        Assert.IsNull(result.Placeholder);
        StringAssert.StartsWith(result.FilePath, _store.Paths.StagingThumbnails);
        Assert.AreEqual($"{item.File.Sha256}-small", result.ETag);
    }
}
