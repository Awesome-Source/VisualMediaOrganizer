using System.Globalization;
using Apollo.Core.Interfaces;

namespace VisualMediaOrganizer.Infrastructure.Database;

/// <summary>
/// A DateTime field X is stored as XTicks (UTC ticks, used for all reading) and XIso (round-trip text, debugging only).
/// </summary>
public static class DbTime
{
    /// <param name="parameterName">The parameter base name including '@', e.g. "@CreatedUtc".</param>
    public static void Add(Dictionary<string, object?> parameters, string parameterName, DateTime value)
    {
        var utc = ToUtc(value);
        parameters[parameterName + "Ticks"] = utc.Ticks;
        parameters[parameterName + "Iso"] = utc.ToString("O", CultureInfo.InvariantCulture);
    }

    public static void AddNullable(Dictionary<string, object?> parameters, string parameterName, DateTime? value)
    {
        if (value.HasValue)
        {
            Add(parameters, parameterName, value.Value);
            return;
        }

        parameters[parameterName + "Ticks"] = null;
        parameters[parameterName + "Iso"] = null;
    }

    /// <param name="columnName">The field name without suffix, e.g. "CreatedUtc".</param>
    public static DateTime Read(IRowParser row, string columnName)
    {
        return new DateTime(row.GetLong(columnName + "Ticks"), DateTimeKind.Utc);
    }

    public static DateTime? ReadNullable(IRowParser row, string columnName)
    {
        var ticks = row.GetNullableLong(columnName + "Ticks");
        return ticks.HasValue ? new DateTime(ticks.Value, DateTimeKind.Utc) : null;
    }

    public static DateTime ToUtc(DateTime value)
    {
        return value.Kind switch
        {
            DateTimeKind.Utc => value,
            DateTimeKind.Local => value.ToUniversalTime(),
            _ => DateTime.SpecifyKind(value, DateTimeKind.Utc),
        };
    }
}
