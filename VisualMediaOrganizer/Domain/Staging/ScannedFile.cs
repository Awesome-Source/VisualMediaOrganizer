using VisualMediaOrganizer.Domain.Media;

namespace VisualMediaOrganizer.Domain.Staging;

/// <summary>A source file read and hashed by the scan.</summary>
public sealed record ScannedFile(
    string FullPath,
    string Sha256,
    long FileSize,
    DateTime CreatedUtc,
    DateTime ModifiedUtc,
    int? Orientation,
    FileTypeInfo FileType)
{
    public string FileName => Path.GetFileName(FullPath);

    public DateTime TimestampUtc => FileTimestampRule.Initial(CreatedUtc, ModifiedUtc);
}
