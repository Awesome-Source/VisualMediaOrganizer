namespace VisualMediaOrganizer.Domain.Jobs;

/// <summary>Counters of a background job. Scan/import jobs and verify jobs use different subsets.</summary>
public sealed class JobCounters
{
    public int Scanned { get; set; }
    public int New { get; set; }
    public int KnownIrrelevant { get; set; }
    public int AlreadyInLibrary { get; set; }
    public int Duplicates { get; set; }
    public int Imported { get; set; }
    public int MarkedIrrelevant { get; set; }
    public int Warnings { get; set; }
    public int Errors { get; set; }
    public int Checked { get; set; }
    public int Missing { get; set; }
    public int Corrupt { get; set; }
    public int Orphan { get; set; }
}
