using VisualMediaOrganizer.Domain.Media;
using VisualMediaOrganizer.Domain.Staging;
using VisualMediaOrganizer.Tests.TestSupport;

namespace VisualMediaOrganizer.Tests.Domain;

[TestClass]
public sealed class StagingAggregatorTests
{
    private const string Root = @"C:\src";

    private static ScannedFile File(string path, string sha, DateTime timestampUtc, string extension = "jpg")
    {
        return new ScannedFile(path, sha, 100, timestampUtc, timestampUtc, null, FileTypeRegistry.GetByExtension(extension));
    }

    private static AggregatedStagedItem Single(bool prestructured, params ScannedFile[] files)
    {
        var items = StagingAggregator.Aggregate(files, Root, prestructured, TimeZoneInfo.Utc);
        Assert.AreEqual(1, items.Count);
        return items[0];
    }

    [TestMethod]
    public void SameHash_BecomesOneItemWithTheEarliestFileAsRepresentative()
    {
        var copy = File(@"C:\src\copy\a.jpg", "h1", TestFiles.Utc(2024));
        var original = File(@"C:\src\orig\a.jpg", "h1", TestFiles.Utc(2020));

        var item = Single(false, copy, original);

        Assert.AreEqual(original.FullPath, item.Representative.FullPath);
        CollectionAssert.AreEqual(new[] { original.FullPath, copy.FullPath }, item.SourcePaths.ToArray());
        Assert.AreEqual(1, item.DuplicateCount);
        Assert.AreEqual(2020, item.Year);
    }

    [TestMethod]
    public void Timestamp_IsTheEarlierOfCreatedAndModified()
    {
        var file = new ScannedFile(@"C:\src\a.jpg", "h1", 1, TestFiles.Utc(2024), TestFiles.Utc(2019), null, FileTypeRegistry.GetByExtension("jpg"));
        var item = Single(false, file);
        Assert.AreEqual(2019, item.Year);
    }

    [TestMethod]
    public void NotPrestructured_DetectsNothing()
    {
        var item = Single(false, File(@"C:\src\2023\Holiday\a.jpg", "h1", TestFiles.Utc(2023)));
        Assert.IsNull(item.DetectedCollectionName);
        Assert.IsNull(item.PrefillCollectionName);
    }

    [TestMethod]
    public void Prestructured_PrefillsTheDetectedCollection()
    {
        var item = Single(true, File(@"C:\src\2023\Holiday\a.jpg", "h1", TestFiles.Utc(2023)));
        Assert.AreEqual(2023, item.DetectedYear);
        Assert.AreEqual("Holiday", item.DetectedCollectionName);
        Assert.AreEqual("Holiday", item.PrefillCollectionName);
        Assert.IsFalse(item.HasYearConflict);
        Assert.AreEqual(0, item.Warnings.Count);
    }

    [TestMethod]
    public void FolderYearWins_AndIsReportedAsConflict()
    {
        var item = Single(true, File(@"C:\src\2023\Holiday\a.jpg", "h1", TestFiles.Utc(2021)));
        Assert.AreEqual(2023, item.Year);
        Assert.IsTrue(item.HasYearConflict);
        Assert.AreEqual(2021, item.Representative.TimestampUtc.Year);
        Assert.IsTrue(item.Warnings.Any(w => w.Kind == StagedWarningKind.YearConflict));
    }

    [TestMethod]
    public void HashInTwoCollections_IsNotPrefilled()
    {
        var item = Single(
            true,
            File(@"C:\src\2023\Holiday\a.jpg", "h1", TestFiles.Utc(2023)),
            File(@"C:\src\2023\Beach\a.jpg", "h1", TestFiles.Utc(2023)));

        Assert.IsNull(item.PrefillCollectionName);
        Assert.IsTrue(item.Warnings.Any(w => w.Kind == StagedWarningKind.DuplicateConflict));
    }

    [TestMethod]
    public void HashInOneCollectionAndOutsideYearFolders_IsPrefilled()
    {
        var item = Single(
            true,
            File(@"C:\src\2023\Holiday\a.jpg", "h1", TestFiles.Utc(2023)),
            File(@"C:\src\2023\a.jpg", "h1", TestFiles.Utc(2023)),
            File(@"C:\src\loose\a.jpg", "h1", TestFiles.Utc(2023)));

        Assert.AreEqual("Holiday", item.PrefillCollectionName);
    }

    [TestMethod]
    public void SameCollectionWithDifferentCase_CountsAsOneDetection()
    {
        var item = Single(
            true,
            File(@"C:\src\2023\Holiday\a.jpg", "h1", TestFiles.Utc(2023)),
            File(@"C:\src\2023\HOLIDAY\a.jpg", "h1", TestFiles.Utc(2023, 7)));

        Assert.AreEqual("Holiday", item.PrefillCollectionName);
    }

    [TestMethod]
    public void InvalidFolderName_IsNotPrefilled()
    {
        var item = Single(true, File(@"C:\src\2023\CON\a.jpg", "h1", TestFiles.Utc(2023)));
        Assert.AreEqual("CON", item.DetectedCollectionName);
        Assert.IsNull(item.PrefillCollectionName);
        Assert.IsTrue(item.Warnings.Any(w => w.Kind == StagedWarningKind.InvalidCollectionName));
    }

    [TestMethod]
    public void BrowserUnsupportedFormat_IsFlaggedWithWarning()
    {
        var item = Single(false, File(@"C:\src\a.heic", "h1", TestFiles.Utc(2023), "heic"));
        Assert.IsTrue(item.IsBrowserUnsupported);
        Assert.IsTrue(item.Warnings.Any(w => w.Kind == StagedWarningKind.BrowserUnsupported));
    }
}
