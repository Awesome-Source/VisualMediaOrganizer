namespace VisualMediaOrganizer.Application.Maintenance;

/// <summary>The result of a store verification: paths (relative to the media store) of missing, corrupt and orphan files.</summary>
public sealed record VerifyReport(IReadOnlyList<string> Missing, IReadOnlyList<string> Corrupt, IReadOnlyList<string> Orphan)
{
    public int FindingCount => Missing.Count + Corrupt.Count + Orphan.Count;
}
