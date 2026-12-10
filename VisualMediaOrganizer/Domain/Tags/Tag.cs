namespace VisualMediaOrganizer.Domain.Tags;

/// <summary>A label, person or location. <see cref="Name"/> is unique and case-sensitive.</summary>
public sealed record Tag(
    int Id,
    TagKind Kind,
    string Name,
    string NameKey,
    DateTime? LastUsedUtc,
    int UsageCount);
