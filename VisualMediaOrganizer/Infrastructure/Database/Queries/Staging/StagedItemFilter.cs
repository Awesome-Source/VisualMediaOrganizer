using VisualMediaOrganizer.Domain.Staging;

namespace VisualMediaOrganizer.Infrastructure.Database.Queries.Staging;

/// <summary>Filters of the staging grid. Null means "any".</summary>
public sealed record StagedItemFilter
{
    public StagedItemKind? Kind { get; init; }
    public StagingDecision? Decision { get; init; }
    public int? Year { get; init; }
    public StagedCollectionNode? Collection { get; init; }
    public bool? HasWarning { get; init; }
    public string? Query { get; init; }

    /// <summary>True: only items that need a decision (everything except items already in the library).</summary>
    public bool NeedsDecision { get; init; }
}
