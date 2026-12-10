using System.Diagnostics.CodeAnalysis;

namespace VisualMediaOrganizer.Domain.Media;

/// <summary>The supported file types, defined in code. Extensions are matched case-insensitively.</summary>
public static class FileTypeRegistry
{
    private static readonly FileTypeInfo[] Types =
    [
        new("jpg", MediaType.Image, "image/jpeg", true, ThumbnailRenderer.SystemDrawing),
        new("jpeg", MediaType.Image, "image/jpeg", true, ThumbnailRenderer.SystemDrawing),
        new("png", MediaType.Image, "image/png", true, ThumbnailRenderer.SystemDrawing),
        new("gif", MediaType.Image, "image/gif", true, ThumbnailRenderer.SystemDrawing),
        new("bmp", MediaType.Image, "image/bmp", true, ThumbnailRenderer.SystemDrawing),
        new("tif", MediaType.Image, "image/tiff", false, ThumbnailRenderer.SystemDrawing),
        new("tiff", MediaType.Image, "image/tiff", false, ThumbnailRenderer.SystemDrawing),
        new("webp", MediaType.Image, "image/webp", true, ThumbnailRenderer.Ffmpeg),
        new("heic", MediaType.Image, "image/heic", false, ThumbnailRenderer.Ffmpeg),
        new("heif", MediaType.Image, "image/heif", false, ThumbnailRenderer.Ffmpeg),
        new("mp4", MediaType.Video, "video/mp4", true, ThumbnailRenderer.Ffmpeg),
        new("mov", MediaType.Video, "video/quicktime", true, ThumbnailRenderer.Ffmpeg),
        new("m4v", MediaType.Video, "video/x-m4v", true, ThumbnailRenderer.Ffmpeg),
        new("webm", MediaType.Video, "video/webm", true, ThumbnailRenderer.Ffmpeg),
        new("avi", MediaType.Video, "video/x-msvideo", false, ThumbnailRenderer.Ffmpeg),
        new("mkv", MediaType.Video, "video/x-matroska", false, ThumbnailRenderer.Ffmpeg),
        new("3gp", MediaType.Video, "video/3gpp", false, ThumbnailRenderer.Ffmpeg),
    ];

    private static readonly Dictionary<string, FileTypeInfo> ByExtension =
        Types.ToDictionary(t => t.Extension, StringComparer.OrdinalIgnoreCase);

    public static IReadOnlyList<FileTypeInfo> All => Types;

    /// <summary>Normalizes an extension: no leading dot, lower-case.</summary>
    public static string NormalizeExtension(string extension)
    {
        return extension.TrimStart('.').ToLowerInvariant();
    }

    public static bool TryGetByExtension(string extension, [MaybeNullWhen(false)] out FileTypeInfo fileType)
    {
        return ByExtension.TryGetValue(NormalizeExtension(extension), out fileType);
    }

    public static bool TryGetByPath(string path, [MaybeNullWhen(false)] out FileTypeInfo fileType)
    {
        return TryGetByExtension(Path.GetExtension(path), out fileType);
    }

    public static FileTypeInfo GetByExtension(string extension)
    {
        if (!TryGetByExtension(extension, out var fileType))
        {
            throw new ArgumentException($"Unsupported file extension '{extension}'.", nameof(extension));
        }

        return fileType;
    }

    public static bool IsSupported(string path)
    {
        return TryGetByPath(path, out _);
    }
}
