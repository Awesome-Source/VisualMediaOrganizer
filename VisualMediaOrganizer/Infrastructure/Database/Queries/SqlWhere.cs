using System.Text.Json;

namespace VisualMediaOrganizer.Infrastructure.Database.Queries;

/// <summary>Collects the conditions and parameters of a WHERE clause.</summary>
public sealed class SqlWhere
{
    private readonly List<string> _conditions = [];

    public Dictionary<string, object?> Parameters { get; } = new();

    /// <summary>The combined clause; "1 = 1" when there are no conditions.</summary>
    public string Clause => _conditions.Count == 0 ? "1 = 1" : string.Join(" AND ", _conditions.Select(c => $"({c})"));

    public SqlWhere Add(string condition)
    {
        _conditions.Add(condition);
        return this;
    }

    public SqlWhere Add(string condition, string parameterName, object? value)
    {
        _conditions.Add(condition);
        Parameters[parameterName] = value;
        return this;
    }

    /// <summary>
    /// Restricts the rows to the given ids. The ids are passed as one JSON array parameter (json_each), so any number
    /// of ids works without hitting SQLite's parameter limit.
    /// </summary>
    public SqlWhere AddIdSet(string alias, IEnumerable<int> ids)
    {
        return Add($"{alias}.Id IN (SELECT value FROM json_each(@FIdSet))", "@FIdSet", JsonSerializer.Serialize(ids.Distinct()));
    }

    /// <summary>A copy of the parameters, to extend for one statement.</summary>
    public Dictionary<string, object?> CopyParameters()
    {
        return new Dictionary<string, object?>(Parameters);
    }
}
