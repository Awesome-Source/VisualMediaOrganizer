using VisualMediaOrganizer.Domain.Staging;

namespace VisualMediaOrganizer.Tests.Domain;

[TestClass]
public sealed class PrestructuredPathParserTests
{
    private const string Root = @"C:\src";

    [TestMethod]
    public void FileInCollectionFolder_IsDetected()
    {
        var location = PrestructuredPathParser.Parse(Root, @"C:\src\2023\Holiday Italy\a.jpg");
        Assert.AreEqual(new PrestructuredLocation(2023, "Holiday Italy"), location);
    }

    [TestMethod]
    public void DeeperFolders_BelongToTheFirstLevelCollection()
    {
        var location = PrestructuredPathParser.Parse(Root, @"C:\src\2023\Holiday Italy\Day 1\sub\a.jpg");
        Assert.AreEqual(new PrestructuredLocation(2023, "Holiday Italy"), location);
    }

    [TestMethod]
    [DataRow(@"C:\src\2023\a.jpg")]
    [DataRow(@"C:\src\a.jpg")]
    [DataRow(@"C:\src\Misc\Holiday\a.jpg")]
    [DataRow(@"C:\src\1899\Holiday\a.jpg")]
    [DataRow(@"C:\src\2101\Holiday\a.jpg")]
    [DataRow(@"C:\src\02023\Holiday\a.jpg")]
    [DataRow(@"C:\other\2023\Holiday\a.jpg")]
    public void OtherPaths_AreNotDetected(string path)
    {
        Assert.IsNull(PrestructuredPathParser.Parse(Root, path));
    }

    [TestMethod]
    public void YearFolders_AreFourDigitsBetween1900And2100()
    {
        Assert.IsTrue(PrestructuredPathParser.TryParseYearFolder("1900", out _));
        Assert.IsTrue(PrestructuredPathParser.TryParseYearFolder("2100", out var year));
        Assert.AreEqual(2100, year);
        Assert.IsFalse(PrestructuredPathParser.TryParseYearFolder("20a3", out _));
        Assert.IsFalse(PrestructuredPathParser.TryParseYearFolder("２０２３", out _));
    }
}
