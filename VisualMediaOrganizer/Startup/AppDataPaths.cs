namespace VisualMediaOrganizer.Startup;

/// <summary>
/// The per-user locations of the app in %APPDATA%\VisualMediaOrganizer\: the configuration file and the logs.
/// </summary>
public static class AppDataPaths
{
    public const string ConfigFileName = "config.json";

    public static string Root { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "VisualMediaOrganizer");

    public static string LogDirectory { get; } = Path.Combine(Root, "logs");

    public static string ConfigFile { get; } = Path.Combine(Root, ConfigFileName);
}
