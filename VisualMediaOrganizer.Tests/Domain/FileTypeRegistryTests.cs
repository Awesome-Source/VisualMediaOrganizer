using VisualMediaOrganizer.Domain.Media;

namespace VisualMediaOrganizer.Tests.Domain;

[TestClass]
public sealed class FileTypeRegistryTests
{
    [TestMethod]
    [DataRow("IMG.JPG")]
    [DataRow("img.jpg")]
    [DataRow("a.Jpeg")]
    [DataRow("clip.MOV")]
    [DataRow("photo.heic")]
    [DataRow("x.3gp")]
    public void SupportedExtensions_AreMatchedCaseInsensitively(string fileName)
    {
        Assert.IsTrue(FileTypeRegistry.IsSupported(fileName));
    }

    [TestMethod]
    [DataRow("notes.txt")]
    [DataRow("raw.cr2")]
    [DataRow("noextension")]
    public void OtherExtensions_AreNotSupported(string fileName)
    {
        Assert.IsFalse(FileTypeRegistry.IsSupported(fileName));
    }

    [TestMethod]
    public void Registry_DescribesBrowserSupportAndRenderer()
    {
        var heic = FileTypeRegistry.GetByExtension(".HEIC");
        Assert.AreEqual(MediaType.Image, heic.MediaType);
        Assert.IsFalse(heic.BrowserCanDisplay);
        Assert.AreEqual(ThumbnailRenderer.Ffmpeg, heic.ThumbnailRenderer);
        Assert.IsFalse(heic.SupportsOrientation);

        var jpg = FileTypeRegistry.GetByExtension("jpg");
        Assert.AreEqual("image/jpeg", jpg.MimeType);
        Assert.IsTrue(jpg.SupportsOrientation);

        var mkv = FileTypeRegistry.GetByExtension("mkv");
        Assert.AreEqual(MediaType.Video, mkv.MediaType);
        Assert.IsFalse(mkv.BrowserCanDisplay);
    }

    [TestMethod]
    public void Registry_ContainsAllSeventeenExtensions()
    {
        Assert.AreEqual(17, FileTypeRegistry.All.Count);
    }
}
