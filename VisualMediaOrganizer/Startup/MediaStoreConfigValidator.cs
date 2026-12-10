using VisualMediaOrganizer.Infrastructure.FileSystem;

namespace VisualMediaOrganizer.Startup;

/// <summary>
/// Validates MediaStorePath from config.json. The app never creates the media store folder itself:
/// a missing folder may be a typo or a disconnected drive.
/// </summary>
public static class MediaStoreConfigValidator
{
    public const string ConfigurationKey = "MediaStorePath";
    public const string Placeholder = "<MEDIA_STORE_PATH>";

    /// <summary>Returns the full path of the media store or throws <see cref="StartupConfigurationException"/>.</summary>
    public static string Validate(IFileSystem fileSystem, string? configuredPath)
    {
        var configFile = AppDataPaths.ConfigFile;

        if (string.IsNullOrWhiteSpace(configuredPath))
        {
            throw new StartupConfigurationException(
                $"'{ConfigurationKey}' is missing in '{configFile}'. Set it to the absolute path of an existing folder.");
        }

        if (configuredPath.Trim() == Placeholder)
        {
            throw new StartupConfigurationException(
                $"'{ConfigurationKey}' in '{configFile}' still contains the placeholder {Placeholder}. Replace it with the absolute path of an existing folder.");
        }

        if (!Path.IsPathFullyQualified(configuredPath))
        {
            throw new StartupConfigurationException(
                $"'{ConfigurationKey}' in '{configFile}' must be an absolute path, but is '{configuredPath}'.");
        }

        var fullPath = fileSystem.GetFullPath(configuredPath);
        if (!fileSystem.DirectoryExists(fullPath))
        {
            throw new StartupConfigurationException(
                $"The media store folder '{fullPath}' does not exist. Check '{ConfigurationKey}' in '{configFile}' for typos or connect the drive. The app does not create this folder.");
        }

        return fullPath;
    }
}
