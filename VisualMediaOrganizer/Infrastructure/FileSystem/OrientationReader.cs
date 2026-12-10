using System.Drawing;
using System.Runtime.InteropServices;

namespace VisualMediaOrganizer.Infrastructure.FileSystem;

/// <summary>
/// Reads the EXIF orientation tag (0x0112, values 1–8) with GDI+ without decoding the whole image.
/// Returns null when the tag is missing or the file cannot be opened by GDI+.
/// </summary>
public sealed class OrientationReader
{
    private const int OrientationPropertyId = 0x0112;

    private readonly IFileSystem _fileSystem;

    public OrientationReader(IFileSystem fileSystem)
    {
        _fileSystem = fileSystem;
    }

    public int? Read(string path)
    {
        try
        {
            using var stream = _fileSystem.OpenRead(path);
            using var image = Image.FromStream(stream, useEmbeddedColorManagement: false, validateImageData: false);
            if (!image.PropertyIdList.Contains(OrientationPropertyId))
            {
                return null;
            }

            var value = image.GetPropertyItem(OrientationPropertyId)?.Value;
            if (value == null || value.Length < 2)
            {
                return null;
            }

            int orientation = BitConverter.ToUInt16(value, 0);
            return orientation is >= 1 and <= 8 ? orientation : null;
        }
        catch (Exception exception) when (exception is ArgumentException or OutOfMemoryException or IOException or ExternalException)
        {
            return null;
        }
    }
}
