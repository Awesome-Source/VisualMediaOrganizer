using System.Text;

namespace VisualMediaOrganizer.Domain.Common;

/// <summary>
/// Builds the normalized key used for searching and for case-insensitive uniqueness
/// (SQLite LIKE/NOCASE only fold ASCII letters).
/// </summary>
public static class SearchKey
{
    public static string From(string value)
    {
        return value.Normalize(NormalizationForm.FormC).ToUpperInvariant();
    }
}
