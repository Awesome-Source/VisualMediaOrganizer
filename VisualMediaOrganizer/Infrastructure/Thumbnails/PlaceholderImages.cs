using System.Text;

namespace VisualMediaOrganizer.Infrastructure.Thumbnails;

public enum PlaceholderKind
{
    Image,
    Video,
    SourceUnavailable
}

/// <summary>Generic SVG placeholders served when no thumbnail can be rendered. They are never saved as thumbnails.</summary>
public static class PlaceholderImages
{
    public const string ContentType = "image/svg+xml";

    private static readonly byte[] ImageSvg = Svg(
        """<rect x="110" y="95" width="100" height="70" rx="6" fill="none" stroke="#8a90b8" stroke-width="6"/><circle cx="138" cy="118" r="9" fill="#8a90b8"/><path d="M116 158l30-30 20 20 14-14 26 24z" fill="#8a90b8"/>""",
        "No preview");

    private static readonly byte[] VideoSvg = Svg(
        """<rect x="110" y="95" width="100" height="70" rx="6" fill="none" stroke="#8a90b8" stroke-width="6"/><path d="M148 110v40l32-20z" fill="#8a90b8"/>""",
        "No preview");

    private static readonly byte[] SourceUnavailableSvg = Svg(
        """<circle cx="160" cy="128" r="34" fill="none" stroke="#c0392b" stroke-width="6"/><path d="M136 104l48 48" stroke="#c0392b" stroke-width="6"/>""",
        "Source unavailable");

    public static byte[] For(PlaceholderKind kind)
    {
        return kind switch
        {
            PlaceholderKind.Video => VideoSvg,
            PlaceholderKind.SourceUnavailable => SourceUnavailableSvg,
            _ => ImageSvg,
        };
    }

    private static byte[] Svg(string icon, string caption)
    {
        var svg =
            $"""<svg xmlns="http://www.w3.org/2000/svg" width="320" height="240" viewBox="0 0 320 240"><rect width="320" height="240" fill="#eef0fb"/>{icon}<text x="160" y="205" font-family="Segoe UI, sans-serif" font-size="18" text-anchor="middle" fill="#5a5f80">{caption}</text></svg>""";
        return Encoding.UTF8.GetBytes(svg);
    }
}
