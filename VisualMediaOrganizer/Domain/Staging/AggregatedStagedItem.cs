namespace VisualMediaOrganizer.Domain.Staging;

/// <summary>All scanned files with one hash, merged into the data of one future StagedItem.</summary>
public sealed class AggregatedStagedItem
{
    public required ScannedFile Representative { get; init; }

    /// <summary>All source paths, the representative first.</summary>
    public required IReadOnlyList<string> SourcePaths { get; init; }

    public required int Year { get; init; }
    public int? DetectedYear { get; init; }
    public string? DetectedCollectionName { get; init; }
    public bool HasYearConflict { get; init; }

    /// <summary>The detected collection name to prefill, if the detection is unique and valid.</summary>
    public string? PrefillCollectionName { get; init; }

    public bool IsBrowserUnsupported { get; init; }
    public List<StagingWarning> Warnings { get; } = [];

    public string Sha256 => Representative.Sha256;
    public int DuplicateCount => SourcePaths.Count - 1;
}
