using Microsoft.Net.Http.Headers;
using VisualMediaOrganizer.Application.Thumbnails;
using VisualMediaOrganizer.Domain.Common;
using VisualMediaOrganizer.Infrastructure.FileSystem;
using VisualMediaOrganizer.Infrastructure.Thumbnails;

namespace VisualMediaOrganizer.Api.Common;

/// <summary>HTTP results for media content (with range support) and thumbnails (with ETag caching).</summary>
public static class MediaFileResults
{
    /// <summary>
    /// Serves a file with HTTP range support. It is opened with shared read/write/delete access, so playing a video
    /// does not block moves and renames in the media store.
    /// </summary>
    public static IResult Content(IFileSystem fileSystem, string absolutePath, string contentType)
    {
        if (!fileSystem.FileExists(absolutePath))
        {
            throw new NotFoundException("The file is not available.");
        }

        var lastModified = fileSystem.GetLastWriteTimeUtc(absolutePath);
        var stream = fileSystem.OpenRead(absolutePath);
        return TypedResults.File(stream, contentType, lastModified: lastModified, enableRangeProcessing: true);
    }

    /// <summary>
    /// A thumbnail with a long max-age and its SHA-256 (plus size) as ETag; a matching If-None-Match answers 304.
    /// Placeholders are never cached.
    /// </summary>
    public static IResult Thumbnail(IFileSystem fileSystem, HttpResponse response, ThumbnailResult result)
    {
        if (result.Placeholder is { } kind)
        {
            response.Headers.CacheControl = "no-store";
            return TypedResults.Bytes(PlaceholderImages.For(kind), PlaceholderImages.ContentType);
        }

        response.Headers.CacheControl = "private, max-age=31536000";
        var stream = fileSystem.OpenRead(result.FilePath!);
        return TypedResults.File(stream, "image/jpeg", entityTag: new EntityTagHeaderValue($"\"{result.ETag}\""));
    }
}
