namespace VisualMediaOrganizer.Domain.Media;

/// <summary>
/// A remembered irrelevant item. <see cref="StoredPath"/> points into trash/ for a former library item,
/// and is null for items marked irrelevant in staging or after the trash was emptied.
/// </summary>
public sealed record IrrelevantItem(
    int Id,
    MediaFileData File,
    string? StoredPath,
    int? ImportJobId,
    DateTime MarkedIrrelevantAtUtc);
