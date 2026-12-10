using VisualMediaOrganizer.Domain.Common;
using VisualMediaOrganizer.Domain.Media;
using VisualMediaOrganizer.Domain.Paths;

namespace VisualMediaOrganizer.Tests.Domain;

[TestClass]
public sealed class SearchKeyAndPathTests
{
    [TestMethod]
    public void SearchKey_FoldsNonAsciiCase()
    {
        // U+00D6 = 'Ö', U+00F6 = 'ö'
        Assert.AreEqual(SearchKey.From("Öl"), SearchKey.From("öl"));
    }

    [TestMethod]
    public void SearchKey_NormalizesUnicodeForm()
    {
        var decomposed = "ö";
        var composed = "ö";
        Assert.AreEqual(SearchKey.From(composed), SearchKey.From(decomposed));
    }

    [TestMethod]
    public void CollisionNames_AppendNumberBeforeExtension()
    {
        CollectionAssert.AreEqual(
            new[] { "a.jpg", "a (2).jpg", "a (3).jpg" },
            CollisionNameGenerator.Candidates("a.jpg").Take(3).ToArray());
        Assert.AreEqual("README (2)", CollisionNameGenerator.Candidates("README").Skip(1).First());
    }

    [TestMethod]
    public void StoredPaths_AreRelativeToTheStore()
    {
        Assert.AreEqual(Path.Combine("library", "2023", "Holiday Italy", "a.jpg"), StoredPaths.LibraryFile(2023, "Holiday Italy", "a.jpg"));
        Assert.AreEqual(Path.Combine("trash", "2023", "Holiday Italy", "a.jpg"), StoredPaths.TrashFile(2023, "Holiday Italy", "a.jpg"));
        Assert.AreEqual(StoredPaths.Key(@"library\2023\X\A.JPG"), StoredPaths.Key(@"library\2023\x\a.jpg"));
    }

    [TestMethod]
    public void FileTimestamp_IsTheEarlierOfCreatedAndModified()
    {
        var early = new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var late = new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        Assert.AreEqual(early, FileTimestampRule.Initial(late, early));
        Assert.AreEqual(early, FileTimestampRule.Initial(early, late));
    }

    [TestMethod]
    public void LocalYear_UsesTheLocalTimeZone()
    {
        var utc = new DateTime(2023, 12, 31, 23, 30, 0, DateTimeKind.Utc);
        var plusOne = TimeZoneInfo.CreateCustomTimeZone("plus1", TimeSpan.FromHours(1), "plus1", "plus1");
        Assert.AreEqual(2023, LocalYear.Of(utc, TimeZoneInfo.Utc));
        Assert.AreEqual(2024, LocalYear.Of(utc, plusOne));
    }
}
