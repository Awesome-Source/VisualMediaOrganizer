namespace VisualMediaOrganizer.Application.Scanning;

/// <summary>Bounded parallelism of hashing (default: half the processor count, at least 1).</summary>
public sealed record ScanOptions(int Parallelism)
{
    public const int MaxFileNameLength = 100;
    public const int MaxPathLength = 260;

    public static ScanOptions Default { get; } = new(Math.Max(1, Environment.ProcessorCount / 2));
}
