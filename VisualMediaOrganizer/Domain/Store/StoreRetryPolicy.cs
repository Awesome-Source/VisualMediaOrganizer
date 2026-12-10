namespace VisualMediaOrganizer.Domain.Store;

/// <summary>
/// How often a file operation in the media store is attempted and how long to pause between attempts.
/// The pauses are short: the request waits for them (files can be locked briefly, e.g. by a virus scanner).
/// </summary>
public sealed record StoreRetryPolicy(int MaxAttempts, IReadOnlyList<TimeSpan> Delays)
{
    public static StoreRetryPolicy Default { get; } = new(
        3,
        [TimeSpan.FromMilliseconds(100), TimeSpan.FromMilliseconds(500)]);

    /// <summary>The pause after the given failed attempt (1-based).</summary>
    public TimeSpan DelayAfterAttempt(int attempt)
    {
        if (Delays.Count == 0)
        {
            return TimeSpan.Zero;
        }

        return Delays[Math.Clamp(attempt - 1, 0, Delays.Count - 1)];
    }
}
