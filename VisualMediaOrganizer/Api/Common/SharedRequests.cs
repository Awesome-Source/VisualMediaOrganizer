namespace VisualMediaOrganizer.Api.Common;

/// <summary>Assign a collection: exactly one of an existing collection id or a new name.</summary>
public sealed record AssignCollectionRequest(IReadOnlyList<int>? Ids, int? CollectionId, string? NewCollectionName)
{
    public IReadOnlyList<int> IdList => Ids ?? Array.Empty<int>();
}

/// <summary>Edit a file timestamp; a collection of the new year may (library: must) be given when the year changes.</summary>
public sealed record FileTimestampRequest(DateTime FileTimestampUtc, int? CollectionId, string? NewCollectionName);

/// <summary>A number of affected items or files.</summary>
public sealed record CountResponse(int Count);
