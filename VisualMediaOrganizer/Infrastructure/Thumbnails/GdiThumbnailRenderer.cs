using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;
using VisualMediaOrganizer.Infrastructure.FileSystem;

namespace VisualMediaOrganizer.Infrastructure.Thumbnails;

/// <summary>Renders JPEG thumbnails with System.Drawing (GDI+), applying the stored EXIF orientation.</summary>
public sealed class GdiThumbnailRenderer
{
    private static readonly ImageCodecInfo JpegEncoder =
        ImageCodecInfo.GetImageEncoders().First(codec => codec.FormatID == ImageFormat.Jpeg.Guid);

    private readonly IFileSystem _fileSystem;
    private readonly ILogger<GdiThumbnailRenderer> _logger;

    public GdiThumbnailRenderer(IFileSystem fileSystem, ILogger<GdiThumbnailRenderer> logger)
    {
        _fileSystem = fileSystem;
        _logger = logger;
    }

    /// <summary>Writes the thumbnail to the new file <paramref name="targetPath"/>; false if GDI+ cannot decode the source.</summary>
    public bool TryRender(string sourcePath, string targetPath, ThumbnailSpec spec, int? orientation)
    {
        try
        {
            using var stream = _fileSystem.OpenRead(sourcePath);
            using var image = Image.FromStream(stream, useEmbeddedColorManagement: false, validateImageData: true);
            var (width, height) = ScaledSize(image.Width, image.Height, spec.MaxEdge);

            using var bitmap = new Bitmap(width, height);
            using (var graphics = Graphics.FromImage(bitmap))
            {
                graphics.Clear(Color.White);
                graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                graphics.SmoothingMode = SmoothingMode.HighQuality;
                graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                graphics.CompositingQuality = CompositingQuality.HighQuality;
                graphics.DrawImage(image, 0, 0, width, height);
            }

            bitmap.RotateFlip(RotateFlipFor(orientation));

            using var parameters = new EncoderParameters(1);
            parameters.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, (long)spec.JpegQuality);
            using var target = _fileSystem.CreateNew(targetPath);
            bitmap.Save(target, JpegEncoder, parameters);
            return true;
        }
        catch (Exception exception) when (exception is ArgumentException or OutOfMemoryException or ExternalException or IOException or UnauthorizedAccessException)
        {
            _logger.LogDebug("GDI+ could not render {Source}: {Error}", sourcePath, exception.Message);
            return false;
        }
    }

    /// <summary>Scales the longest edge down to <paramref name="maxEdge"/>; never upscales.</summary>
    public static (int Width, int Height) ScaledSize(int width, int height, int maxEdge)
    {
        var scale = Math.Min(1.0, maxEdge / (double)Math.Max(width, height));
        return (Math.Max(1, (int)Math.Round(width * scale)), Math.Max(1, (int)Math.Round(height * scale)));
    }

    /// <summary>Maps the EXIF orientation (1–8) to the transformation that shows the image upright.</summary>
    public static RotateFlipType RotateFlipFor(int? orientation)
    {
        return orientation switch
        {
            2 => RotateFlipType.RotateNoneFlipX,
            3 => RotateFlipType.Rotate180FlipNone,
            4 => RotateFlipType.Rotate180FlipX,
            5 => RotateFlipType.Rotate90FlipX,
            6 => RotateFlipType.Rotate90FlipNone,
            7 => RotateFlipType.Rotate270FlipX,
            8 => RotateFlipType.Rotate270FlipNone,
            _ => RotateFlipType.RotateNoneFlipNone,
        };
    }
}
