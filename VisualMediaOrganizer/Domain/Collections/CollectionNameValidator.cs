using VisualMediaOrganizer.Domain.Common;

namespace VisualMediaOrganizer.Domain.Collections;

/// <summary>Validates that a collection name is a valid Windows folder name.</summary>
public static class CollectionNameValidator
{
    public const int MaxLength = 100;

    private static readonly char[] InvalidCharacters = ['\\', '/', ':', '*', '?', '"', '<', '>', '|'];

    private static readonly HashSet<string> ReservedNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL",
        "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
    };

    /// <summary>Returns an error message, or null when the name is valid.</summary>
    public static string? Validate(string? name)
    {
        if (string.IsNullOrEmpty(name) || string.IsNullOrWhiteSpace(name))
        {
            return "The collection name must not be empty.";
        }

        if (name.Length > MaxLength)
        {
            return $"The collection name must not be longer than {MaxLength} characters.";
        }

        if (name.IndexOfAny(InvalidCharacters) >= 0)
        {
            return "The collection name must not contain any of these characters: \\ / : * ? \" < > |";
        }

        if (name.Any(char.IsControl))
        {
            return "The collection name must not contain control characters.";
        }

        if (name != name.Trim())
        {
            return "The collection name must not start or end with spaces.";
        }

        if (name.EndsWith('.'))
        {
            return "The collection name must not end with a dot.";
        }

        var baseName = name.Split('.')[0].TrimEnd();
        if (ReservedNames.Contains(baseName))
        {
            return $"'{name}' is a reserved name in Windows.";
        }

        return null;
    }

    public static void EnsureValid(string? name)
    {
        var error = Validate(name);
        if (error != null)
        {
            throw new DomainValidationException(error);
        }
    }
}
