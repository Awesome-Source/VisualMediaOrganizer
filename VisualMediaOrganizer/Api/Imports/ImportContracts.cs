using VisualMediaOrganizer.Api.Common;
using VisualMediaOrganizer.Application.Staging;
using VisualMediaOrganizer.Domain.Media;
using VisualMediaOrganizer.Domain.Staging;
using VisualMediaOrganizer.Infrastructure.Database.Queries;
using VisualMediaOrganizer.Infrastructure.Database.Queries.Staging;

namespace VisualMediaOrganizer.Api.Imports;

public sealed record ScanRequest(string? RootPath, bool Prestructured);

/// <summary>The pending import with its counts and whether "Complete import" is possible (with the reason if not).</summary>
public sealed record PendingImportResponse(
    int Id,
    DateTime CreatedUtc,
    PendingImportStatus Status,
    string RootPath,
    bool IsPrestructured,
    int ScanJobId,
    int? ImportJobId,
    PendingImportCounts Counts,
    bool CanComplete,
    string? CompleteBlockedReason,
    string? InterruptedNotice)
{
    public static PendingImportResponse From(PendingImportState state)
    {
        var import = state.Import;
        return new PendingImportResponse(
            import.Id,
            import.CreatedUtc,
            import.Status,
            import.RootPath,
            import.IsPrestructured,
            import.ScanJobId,
            import.ImportJobId,
            state.Counts,
            state.CanComplete,
            state.CompleteBlockedReason,
            state.InterruptedNotice);
    }
}

/// <summary>The filter and sort parameters of the staging grid, ids and ranges.</summary>
public sealed class StagedListQuery
{
    public string? Kind { get; set; }
    public string? Decision { get; set; }
    public int? Year { get; set; }

    /// <summary>A collections-tree node: c:&lt;id&gt; or d:&lt;name&gt;.</summary>
    public string? Collection { get; set; }

    public bool? HasWarning { get; set; }

    /// <summary>True: only items that need a decision (not already in the library).</summary>
    public bool? NeedsDecision { get; set; }

    public string? Q { get; set; }
    public string? Sort { get; set; }
    public string? Dir { get; set; }

    public StagedItemFilter ToFilter()
    {
        return new StagedItemFilter
        {
            Kind = QueryParsing.Enum<StagedItemKind>(Kind, "kind"),
            Decision = QueryParsing.Enum<StagingDecision>(Decision, "decision"),
            Year = Year,
            Collection = string.IsNullOrWhiteSpace(Collection) ? null : StagedCollectionNode.Parse(Collection),
            HasWarning = HasWarning,
            Query = Q,
            NeedsDecision = NeedsDecision == true,
        };
    }

    public ListSort ToSort()
    {
        return QueryParsing.Sort(Sort, Dir);
    }
}

/// <summary>The full detail of a staged item, with the availability of its source paths and its warnings.</summary>
public sealed record StagedItemResponse(
    int Id,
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
    bool IsSourceAvailable,
    IReadOnlyList<SourceFileState> Sources,
    IReadOnlyList<StagedWarningRow> Warnings)
{
    public static StagedItemResponse From(StagedItemView view)
    {
        var item = view.Detail.Item;
        var file = item.File;
        return new StagedItemResponse(
            item.Id,
            file.Sha256,
            file.FileSize,
            file.FileCreatedAtUtc,
            file.FileModifiedAtUtc,
            file.FileTimestampUtc,
            file.Year,
            file.MediaType,
            file.FileName,
            file.Extension,
            file.MimeType,
            file.Orientation,
            item.Kind,
            item.Decision,
            item.CollectionId,
            view.Detail.CollectionName,
            item.DetectedYear,
            item.DetectedCollectionName,
            item.HasYearConflict,
            item.IsBrowserUnsupported,
            item.ImportError,
            view.IsSourceAvailable,
            view.Sources,
            view.Detail.Warnings);
    }
}
