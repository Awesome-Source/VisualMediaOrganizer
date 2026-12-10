using VisualMediaOrganizer.Domain.Media;
using VisualMediaOrganizer.Domain.Staging;

namespace VisualMediaOrganizer.Infrastructure.Database.Queries.Staging;

/// <summary>A tile of the staging grid.</summary>
public sealed record StagedListItem(
    int Id,
    string Sha256,
    string FileName,
    MediaType MediaType,
    string Extension,
    long FileSize,
    DateTime FileTimestampUtc,
    int Year,
    int? Orientation,
    StagedItemKind Kind,
    StagingDecision Decision,
    int? CollectionId,
    string? CollectionName,
    int? DetectedYear,
    string? DetectedCollectionName,
    bool HasYearConflict,
    bool IsBrowserUnsupported,
    string? ImportError,
    bool HasWarning);

public sealed record StagedWarningRow(int Id, int? StagedItemId, string FullPath, StagedWarningKind Kind, string Message);

/// <summary>A staged item with its source paths, warnings and the name of its assigned collection.</summary>
public sealed record StagedItemDetail(
    StagedItem Item,
    string? CollectionName,
    IReadOnlyList<string> SourcePaths,
    IReadOnlyList<StagedWarningRow> Warnings);

/// <summary>Counts of the pending import. Decision counts exclude items already in the library.</summary>
public sealed record PendingImportCounts(
    int Total,
    int New,
    int KnownIrrelevant,
    int AlreadyInLibrary,
    int Undecided,
    int DecidedCollection,
    int DecidedIrrelevant,
    int Failed,
    int Warnings,
    int UnstagedFiles)
{
    public int NeedingDecision => Total - AlreadyInLibrary;
}

/// <summary>A node of the review's collections tree; <see cref="Filter"/> is the value of the grid's collection filter.</summary>
public sealed record StagingTreeNode(string Name, string Filter, int ItemCount, int? CollectionId);

/// <summary>A year of the review's collections tree with its detected and assigned collections.</summary>
public sealed record StagingYearNode(int Year, int ItemCount, IReadOnlyList<StagingTreeNode> Detected, IReadOnlyList<StagingTreeNode> Assigned);
