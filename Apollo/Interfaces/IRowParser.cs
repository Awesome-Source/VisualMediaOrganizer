namespace Apollo.Core.Interfaces
{
    public interface IRowParser
    {
        string GetString(string columnName);
        string? GetNullableString(string columnName);
        short GetShort(string columnName);
        short? GetNullableShort(string columnName);
        int GetInt(string columnName);
        int? GetNullableInt(string columnName);
        long GetLong(string columnName);
        long? GetNullableLong(string columnName);
        double GetDouble(string columnName);
        double? GetNullableDouble(string columnName);
        DateTime GetDateTime(string columnName);
        DateTime? GetNullableDateTime(string columnName);
        bool GetBool(string columnName);
        bool? GetNullableBool(string columnName);
    }
}
