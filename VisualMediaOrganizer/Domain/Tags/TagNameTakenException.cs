using VisualMediaOrganizer.Domain.Common;

namespace VisualMediaOrganizer.Domain.Tags;

/// <summary>A tag with the requested name exists already; carries its id so a merge can be offered.</summary>
public sealed class TagNameTakenException : DomainValidationException
{
    public int ExistingTagId { get; }

    public TagNameTakenException(string name, int existingTagId)
        : base($"'{name}' already exists.")
    {
        ExistingTagId = existingTagId;
    }
}
