using VisualMediaOrganizer.Application.Settings;

namespace VisualMediaOrganizer.Api.Settings;

/// <summary>
/// /api/settings: read-only settings (media store, database, ffmpeg from config.json, supported file types)
/// and the ffmpeg test. Nothing is editable through the API.
/// </summary>
public static class SettingsEndpoints
{
    public static void Map(RouteGroupBuilder api)
    {
        var settings = api.MapGroup("/settings").WithTags("Settings");
        settings.MapGet("", (SettingsService service) => service.Get());
        settings.MapPost("/test-ffmpeg", async (SettingsService service) => await service.TestFfmpegAsync());
    }
}
