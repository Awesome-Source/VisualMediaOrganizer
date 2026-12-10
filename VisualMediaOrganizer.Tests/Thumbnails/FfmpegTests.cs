using VisualMediaOrganizer.Application.Settings;
using VisualMediaOrganizer.Infrastructure.Thumbnails;
using VisualMediaOrganizer.Tests.TestSupport;

namespace VisualMediaOrganizer.Tests.Thumbnails;

[TestClass]
public sealed class FfmpegTests
{
    [TestMethod]
    [DataRow("ffmpeg version 7.1-full_build-www.gyan.dev Copyright (c) 2000-2024 the FFmpeg developers", "7.1-full_build-www.gyan.dev", 7)]
    [DataRow("ffmpeg version n6.1.1 Copyright (c) 2000-2023", "n6.1.1", 6)]
    [DataRow("ffmpeg version 4.4.2-0ubuntu0.22.04.1 Copyright", "4.4.2-0ubuntu0.22.04.1", 4)]
    public void ReleaseVersions_AreParsed(string output, string version, int major)
    {
        Assert.AreEqual((version, (int?)major), FfmpegOutputParser.ParseVersion(output));
    }

    [TestMethod]
    [DataRow("ffmpeg version 2024-03-14-git-abcdef-full_build Copyright")]
    [DataRow("ffmpeg version N-112233-gabcdef Copyright")]
    public void GitBuilds_HaveNoMajorVersion(string output)
    {
        var (version, major) = FfmpegOutputParser.ParseVersion(output);
        Assert.IsNotNull(version);
        Assert.IsNull(major);
    }

    [TestMethod]
    public void UnrelatedOutput_HasNoVersion()
    {
        Assert.AreEqual(((string?)null, (int?)null), FfmpegOutputParser.ParseVersion("not ffmpeg"));
    }

    [TestMethod]
    public void Duration_IsParsedFromTheStreamInformation()
    {
        var output = "Input #0, mov,mp4 from 'a.mp4':\n  Duration: 00:01:23.45, start: 0.000000, bitrate: 1000 kb/s";
        Assert.AreEqual(TimeSpan.FromSeconds(83.45), FfmpegOutputParser.ParseDuration(output));
        Assert.IsNull(FfmpegOutputParser.ParseDuration("  Duration: N/A, bitrate: N/A"));
    }

    [TestMethod]
    public void VersionWarning_AppliesBelowVersion7()
    {
        Assert.IsNotNull(SettingsService.VersionWarning(6));
        Assert.IsNull(SettingsService.VersionWarning(7));
        Assert.IsNotNull(SettingsService.VersionWarning(null));
    }

    [TestMethod]
    public void OnlyAnExistingAbsolutePath_IsUsed()
    {
        using var store = new TestMediaStore();
        var fake = store.Files.Create(store.SourceRoot, "ffmpeg.exe");

        Assert.IsNull(FfmpegLocator.Resolve(store.FileSystem, null).Path);
        Assert.IsNull(FfmpegLocator.Resolve(store.FileSystem, "   ").Path);
        Assert.IsNull(FfmpegLocator.Resolve(store.FileSystem, "ffmpeg").Path);
        Assert.IsNotNull(FfmpegLocator.Resolve(store.FileSystem, "ffmpeg").Problem);
        Assert.IsNull(FfmpegLocator.Resolve(store.FileSystem, FfmpegOptions.Placeholder).Path);
        Assert.IsNotNull(FfmpegLocator.Resolve(store.FileSystem, FfmpegOptions.Placeholder).Problem);
        Assert.IsNull(FfmpegLocator.Resolve(store.FileSystem, Path.Combine(store.SourceRoot, "missing.exe")).Path);
        Assert.AreEqual(fake, FfmpegLocator.Resolve(store.FileSystem, fake).Path);
        Assert.IsNull(FfmpegLocator.Resolve(store.FileSystem, fake).Problem);
    }

    [TestMethod]
    public async Task WithoutFfmpeg_TheTestReportsTheProblem()
    {
        using var store = new TestMediaStore();

        var result = await store.Get<SettingsService>().TestFfmpegAsync();

        Assert.IsFalse(result.Works);
        Assert.IsNotNull(result.Error);
        Assert.IsFalse(store.Get<SettingsService>().Get().FfmpegAvailable);
    }
}
