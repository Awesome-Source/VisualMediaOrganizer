namespace VisualMediaOrganizer.Domain.Common;

/// <summary>Calculates the local-time year of a UTC timestamp (never done in SQL).</summary>
public static class LocalYear
{
    public static int Of(DateTime utc, TimeZoneInfo localTimeZone)
    {
        var asUtc = DateTime.SpecifyKind(utc, DateTimeKind.Utc);
        return TimeZoneInfo.ConvertTimeFromUtc(asUtc, localTimeZone).Year;
    }
}
