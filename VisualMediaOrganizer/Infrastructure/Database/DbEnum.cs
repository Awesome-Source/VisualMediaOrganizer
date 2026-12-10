namespace VisualMediaOrganizer.Infrastructure.Database;

/// <summary>Enums are stored as their names (TEXT).</summary>
public static class DbEnum
{
    public static T Parse<T>(string value)
        where T : struct, Enum
    {
        return Enum.Parse<T>(value);
    }

    public static string Text<T>(T value)
        where T : struct, Enum
    {
        return value.ToString();
    }
}
