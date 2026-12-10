namespace VisualMediaOrganizer.Domain.Media;

/// <summary>The file data shared by library items, irrelevant items and staged items.</summary>
public sealed record MediaFileData(
    string Sha256,
    long FileSize,
    DateTime FileCreatedAtUtc,
    DateTime FileModifiedAtUtc,
    DateTime FileTimestampUtc,
    int Year,
    MediaType MediaType,
    string FileName,
    string Extension,
    string MimeType,
    int? Orientation);
