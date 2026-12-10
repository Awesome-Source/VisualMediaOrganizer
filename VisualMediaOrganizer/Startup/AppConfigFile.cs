using System.Text.Encodings.Web;
using System.Text.Json;
using VisualMediaOrganizer.Infrastructure.FileSystem;
using VisualMediaOrganizer.Infrastructure.Thumbnails;

namespace VisualMediaOrganizer.Startup;

/// <summary>
/// Reads config.json. A missing file is created with placeholders and the startup stops, so the user can fill it in;
/// an invalid file stops the startup without being touched.
/// </summary>
public sealed class AppConfigFile
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        // Keeps the placeholders readable: the default encoder escapes '<' and '>' as unicode sequences.
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private readonly IFileSystem _fileSystem;
    private readonly string _path;

    public AppConfigFile(IFileSystem fileSystem, string path)
    {
        _fileSystem = fileSystem;
        _path = path;
    }

    /// <summary>Returns the configuration or throws <see cref="StartupConfigurationException"/>.</summary>
    public AppConfig Load()
    {
        if (!_fileSystem.FileExists(_path))
        {
            CreatePlaceholderFile();
            throw new StartupConfigurationException(
                $"The configuration file '{_path}' was not found. A file with placeholders was created: set " +
                $"'{MediaStoreConfigValidator.ConfigurationKey}' (and optionally '{FfmpegOptions.ConfigurationKey}') " +
                "to absolute paths and restart the app.");
        }

        try
        {
            using var stream = _fileSystem.OpenRead(_path);
            return JsonSerializer.Deserialize<AppConfig>(stream, JsonOptions)
                ?? throw new StartupConfigurationException($"The configuration file '{_path}' is empty.");
        }
        catch (JsonException exception)
        {
            throw new StartupConfigurationException($"The configuration file '{_path}' is not valid JSON: {exception.Message}");
        }
    }

    private void CreatePlaceholderFile()
    {
        var folder = Path.GetDirectoryName(_path);
        if (!string.IsNullOrEmpty(folder))
        {
            _fileSystem.CreateDirectory(folder);
        }

        using var stream = _fileSystem.CreateNew(_path);
        JsonSerializer.Serialize(stream, new AppConfig(MediaStoreConfigValidator.Placeholder, FfmpegOptions.Placeholder), JsonOptions);
    }
}
