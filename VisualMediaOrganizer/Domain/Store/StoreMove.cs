namespace VisualMediaOrganizer.Domain.Store;

public enum StoreMoveKind
{
    File,
    Folder
}

/// <summary>A move of a file or a folder inside the media store. Both paths are relative to the media store.</summary>
public sealed record StoreMove(StoreMoveKind Kind, string FromPath, string ToPath)
{
    /// <summary>The move that undoes this one.</summary>
    public StoreMove Inverse() => this with { FromPath = ToPath, ToPath = FromPath };
}
