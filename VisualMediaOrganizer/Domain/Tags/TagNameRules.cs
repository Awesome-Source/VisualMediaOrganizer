using VisualMediaOrganizer.Domain.Common;

namespace VisualMediaOrganizer.Domain.Tags;

/// <summary>Tag names are trimmed and must not be empty.</summary>
public static class TagNameRules
{
    public static string Normalize(string? name)
    {
        var trimmed = name?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            throw new DomainValidationException("The name must not be empty.");
        }

        return trimmed;
    }
}
