using VisualMediaOrganizer.Domain.Media;

namespace VisualMediaOrganizer.Domain.Staging;

/// <summary>One distinct hash found by the scan, waiting for a decision.</summary>
public sealed record StagedItem(
    int Id,
    int PendingImportId,
    MediaFileData File,
    StagedItemKind Kind,
    StagingDecision Decision,
    int? CollectionId,
    int? DetectedYear,
    string? DetectedCollectionName,
    bool HasYearConflict,
    bool IsBrowserUnsupported,
    string? ImportError,
    string? CopyTempPath);
