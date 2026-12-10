namespace VisualMediaOrganizer.Domain.Staging;

/// <summary>The single pending import (staging area). <see cref="RootPath"/> is absolute.</summary>
public sealed record PendingImport(
    int Id,
    DateTime CreatedUtc,
    PendingImportStatus Status,
    string RootPath,
    bool IsPrestructured,
    int ScanJobId,
    int? ImportJobId);
