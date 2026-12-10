namespace VisualMediaOrganizer.Domain.Media;

/// <summary>
/// The initial file timestamp is the earlier of creation and modification time:
/// copying in Windows Explorer resets the creation time but keeps the modification time.
/// </summary>
public static class FileTimestampRule
{
    public static DateTime Initial(DateTime createdUtc, DateTime modifiedUtc)
    {
        return createdUtc <= modifiedUtc ? createdUtc : modifiedUtc;
    }
}
