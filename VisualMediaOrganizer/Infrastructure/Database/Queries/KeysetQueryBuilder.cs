using Apollo.Core.Interfaces;
using VisualMediaOrganizer.Domain.Common;

namespace VisualMediaOrganizer.Infrastructure.Database.Queries;

/// <summary>
/// Builds and runs keyset-paged queries over a table with the sort columns FileTimestampUtcTicks, FileNameKey and FileSize.
/// The order is total because the Id is always the tiebreaker: <c>ORDER BY sortColumn dir, Id dir</c>, and the next page
/// continues after the key of the last item (<c>(sortColumn, Id) &gt; (@value, @id)</c>, reversed for desc).
/// </summary>
public sealed class KeysetQueryBuilder
{
    private readonly string _from;
    private readonly string _alias;
    private readonly string _sortColumn;
    private readonly bool _isTextSort;
    private readonly bool _descending;
    private readonly SqlWhere _where;

    public KeysetQueryBuilder(string table, string alias, ListSort sort, SqlWhere where)
    {
        _from = $"{table} {alias}";
        _alias = alias;
        _where = where;
        _descending = sort.Direction == SortDirection.Desc;
        (_sortColumn, _isTextSort) = sort.Field switch
        {
            SortField.Name => ($"{alias}.FileNameKey", true),
            SortField.Size => ($"{alias}.FileSize", false),
            _ => ($"{alias}.FileTimestampUtcTicks", false),
        };
    }

    /// <summary>Reads one page after the given position (or the first page) plus the total count of matching items.</summary>
    public KeysetResult<T> Page<T>(
        IWithinTransactionExecutor tx,
        string columns,
        Func<IRowParser, T> map,
        KeysetPosition? after,
        int pageSize)
    {
        var parameters = _where.CopyParameters();
        parameters["@KsLimit"] = pageSize + 1;
        var condition = _where.Clause;
        if (after != null)
        {
            condition += $" AND ({_sortColumn}, {_alias}.Id) {(_descending ? "<" : ">")} (@KsValue, @KsId)";
            AddPosition(parameters, "@KsValue", "@KsId", after);
        }

        var rows = tx.ExecuteQuery(
            $"SELECT {columns}, {_sortColumn} AS KsSortValue, {_alias}.Id AS KsId FROM {_from} WHERE {condition} ORDER BY {OrderBy(reversed: false)} LIMIT @KsLimit",
            r => (Item: map(r), Position: ReadPosition(r)),
            parameters);

        var page = rows.Take(pageSize).ToList();
        var next = rows.Count > pageSize ? page[^1].Position : null;
        return new KeysetResult<T>(page.Select(r => r.Item).ToList(), next, Count(tx));
    }

    public int Count(IWithinTransactionExecutor tx)
    {
        return tx.ExecuteQuery($"SELECT COUNT(*) AS C FROM {_from} WHERE {_where.Clause}", r => r.GetInt("C"), _where.CopyParameters())[0];
    }

    /// <summary>All matching rows in sort order, without paging (for small, id-restricted lookups).</summary>
    public List<T> All<T>(IWithinTransactionExecutor tx, string columns, Func<IRowParser, T> map)
    {
        return tx.ExecuteQuery(
            $"SELECT {columns} FROM {_from} WHERE {_where.Clause} ORDER BY {OrderBy(reversed: false)}",
            map,
            _where.CopyParameters());
    }

    /// <summary>All matching ids in sort order.</summary>
    public List<int> Ids(IWithinTransactionExecutor tx)
    {
        return tx.ExecuteQuery(
            $"SELECT {_alias}.Id AS Id FROM {_from} WHERE {_where.Clause} ORDER BY {OrderBy(reversed: false)}",
            r => r.GetInt("Id"),
            _where.CopyParameters());
    }

    /// <summary>The sort key of an item, regardless of the filter; null if the item does not exist.</summary>
    public KeysetPosition? PositionOf(IWithinTransactionExecutor tx, int id)
    {
        return tx.ExecuteQuery(
            $"SELECT {_sortColumn} AS KsSortValue, {_alias}.Id AS KsId FROM {_from} WHERE {_alias}.Id = @KsTarget",
            ReadPosition,
            new Dictionary<string, object?> { ["@KsTarget"] = id }).FirstOrDefault();
    }

    /// <summary>All matching ids between two sort keys (inclusive, in either order), in sort order.</summary>
    public List<int> IdsBetween(IWithinTransactionExecutor tx, KeysetPosition first, KeysetPosition second)
    {
        var compare = new Dictionary<string, object?>();
        AddPosition(compare, "@KsAValue", "@KsAId", first);
        AddPosition(compare, "@KsBValue", "@KsBId", second);
        var firstIsLower = tx.ExecuteQuery("SELECT (@KsAValue, @KsAId) <= (@KsBValue, @KsBId) AS Ordered", r => r.GetBool("Ordered"), compare)[0];
        var (low, high) = firstIsLower ? (first, second) : (second, first);

        var parameters = _where.CopyParameters();
        AddPosition(parameters, "@KsLowValue", "@KsLowId", low);
        AddPosition(parameters, "@KsHighValue", "@KsHighId", high);
        return tx.ExecuteQuery(
            $"""
            SELECT {_alias}.Id AS Id FROM {_from}
            WHERE {_where.Clause}
              AND ({_sortColumn}, {_alias}.Id) >= (@KsLowValue, @KsLowId)
              AND ({_sortColumn}, {_alias}.Id) <= (@KsHighValue, @KsHighId)
            ORDER BY {OrderBy(reversed: false)}
            """,
            r => r.GetInt("Id"),
            parameters);
    }

    /// <summary>
    /// The matching item right before (<paramref name="next"/> false) or after the given sort key in display order.
    /// Works even if the item at the key itself no longer matches the filter.
    /// </summary>
    public int? Neighbor(IWithinTransactionExecutor tx, KeysetPosition at, bool next)
    {
        var greater = next != _descending;
        var parameters = _where.CopyParameters();
        AddPosition(parameters, "@KsValue", "@KsId", at);
        return tx.ExecuteQuery(
            $"""
            SELECT {_alias}.Id AS Id FROM {_from}
            WHERE {_where.Clause} AND ({_sortColumn}, {_alias}.Id) {(greater ? ">" : "<")} (@KsValue, @KsId)
            ORDER BY {OrderBy(reversed: !next)} LIMIT 1
            """,
            r => (int?)r.GetInt("Id"),
            parameters).FirstOrDefault();
    }

    private string OrderBy(bool reversed)
    {
        var direction = _descending ^ reversed ? "DESC" : "ASC";
        return $"{_sortColumn} {direction}, {_alias}.Id {direction}";
    }

    private KeysetPosition ReadPosition(IRowParser row)
    {
        return _isTextSort
            ? new KeysetPosition(null, row.GetString("KsSortValue"), row.GetInt("KsId"))
            : new KeysetPosition(row.GetLong("KsSortValue"), null, row.GetInt("KsId"));
    }

    private void AddPosition(Dictionary<string, object?> parameters, string valueName, string idName, KeysetPosition position)
    {
        if (_isTextSort ? position.Text == null : position.Number == null)
        {
            throw new DomainValidationException("The cursor does not match the sort order. Load the list again from the start.");
        }

        parameters[valueName] = _isTextSort ? position.Text : position.Number;
        parameters[idName] = position.Id;
    }
}
