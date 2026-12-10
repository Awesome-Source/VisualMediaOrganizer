namespace VisualMediaOrganizer.Infrastructure.Database.Queries;

/// <summary>
/// The sort key of an item in a keyset-paged list: its sort value (a number for timestamp/size, text for name) and its Id.
/// </summary>
public sealed record KeysetPosition(long? Number, string? Text, int Id);
