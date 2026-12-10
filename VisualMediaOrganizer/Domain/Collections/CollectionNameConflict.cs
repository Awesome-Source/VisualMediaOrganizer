using VisualMediaOrganizer.Domain.Common;

namespace VisualMediaOrganizer.Domain.Collections;

/// <summary>Messages for names that collide with an existing collection (same year, same normalized name).</summary>
public static class CollectionNameConflict
{
    public static string ExistingCollectionMessage(string existingName, int year)
    {
        return $"A collection '{existingName}' already exists in {year}.";
    }

    public static DomainValidationException ExistingCollection(string existingName, int year)
    {
        return new DomainValidationException(ExistingCollectionMessage(existingName, year));
    }
}
