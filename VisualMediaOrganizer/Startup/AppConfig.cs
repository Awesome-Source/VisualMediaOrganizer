namespace VisualMediaOrganizer.Startup;

/// <summary>The contents of config.json: the machine-specific paths the app needs at startup.</summary>
/// <param name="MediaStorePath">The absolute path of the existing media store folder.</param>
/// <param name="FfmpegPath">The absolute path of ffmpeg.exe; optional.</param>
public sealed record AppConfig(string? MediaStorePath, string? FfmpegPath);
