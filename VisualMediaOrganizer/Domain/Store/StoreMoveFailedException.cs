namespace VisualMediaOrganizer.Domain.Store;

/// <summary>A file move of a library action failed; the action was undone and nothing changed (HTTP 409).</summary>
public sealed class StoreMoveFailedException : Exception
{
    public StoreMoveFailedException(string message)
        : base(message)
    {
    }

    public StoreMoveFailedException(StoreMove move, Exception inner)
        : base($"Could not move '{move.FromPath}' to '{move.ToPath}': {inner.Message} Nothing was changed.", inner)
    {
    }
}
