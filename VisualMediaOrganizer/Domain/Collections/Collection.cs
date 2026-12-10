namespace VisualMediaOrganizer.Domain.Collections;

/// <summary>A sub-group within a year. <see cref="NormalizedName"/> is unique per year.</summary>
public sealed record Collection(int Id, int Year, string Name, string NormalizedName, DateTime CreatedAtUtc);
