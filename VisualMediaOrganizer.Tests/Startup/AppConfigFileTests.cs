using VisualMediaOrganizer.Infrastructure.Thumbnails;
using VisualMediaOrganizer.Startup;
using VisualMediaOrganizer.Tests.TestSupport;

namespace VisualMediaOrganizer.Tests.Startup;

[TestClass]
public sealed class AppConfigFileTests
{
    private const string ConfigPath = @"C:\AppData\VisualMediaOrganizer\config.json";

    private readonly InMemoryFileSystem _fileSystem = new(TimeProvider.System);

    [TestMethod]
    public void MissingFile_IsCreatedWithPlaceholders_AndStopsTheStartup()
    {
        var configFile = new AppConfigFile(_fileSystem, ConfigPath);

        AssertEx.Throws<StartupConfigurationException>(() => configFile.Load());

        Assert.IsTrue(_fileSystem.FileExists(ConfigPath));
        var config = configFile.Load();
        Assert.AreEqual(MediaStoreConfigValidator.Placeholder, config.MediaStorePath);
        Assert.AreEqual(FfmpegOptions.Placeholder, config.FfmpegPath);
        StringAssert.Contains(ReadText(), MediaStoreConfigValidator.Placeholder);
    }

    [TestMethod]
    public void ExistingFile_IsRead()
    {
        WriteText("{ \"MediaStorePath\": \"D:\\\\Media\", \"FfmpegPath\": \"C:\\\\Tools\\\\ffmpeg.exe\" }");

        var config = new AppConfigFile(_fileSystem, ConfigPath).Load();

        Assert.AreEqual(@"D:\Media", config.MediaStorePath);
        Assert.AreEqual(@"C:\Tools\ffmpeg.exe", config.FfmpegPath);
    }

    [TestMethod]
    public void InvalidJson_StopsTheStartup_AndLeavesTheFileUnchanged()
    {
        const string invalid = "{ \"MediaStorePath\": ";
        WriteText(invalid);

        AssertEx.Throws<StartupConfigurationException>(() => new AppConfigFile(_fileSystem, ConfigPath).Load());

        Assert.AreEqual(invalid, ReadText());
    }

    private void WriteText(string text)
    {
        _fileSystem.CreateDirectory(Path.GetDirectoryName(ConfigPath)!);
        using var writer = new StreamWriter(_fileSystem.CreateNew(ConfigPath));
        writer.Write(text);
    }

    private string ReadText()
    {
        using var reader = new StreamReader(_fileSystem.OpenRead(ConfigPath));
        return reader.ReadToEnd();
    }
}
