namespace VisualMediaOrganizer.Infrastructure.Thumbnails;

/// <summary>Bounded parallelism of thumbnail generation (default: half the processor count, at least 1).</summary>
public sealed record ThumbnailOptions(int Parallelism)
{
    public static ThumbnailOptions Default { get; } = new(Math.Max(1, Environment.ProcessorCount / 2));
}
