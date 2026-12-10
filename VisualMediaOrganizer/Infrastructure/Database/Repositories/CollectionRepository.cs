using Apollo.Core.Interfaces;
using VisualMediaOrganizer.Domain.Collections;
using VisualMediaOrganizer.Domain.Common;

namespace VisualMediaOrganizer.Infrastructure.Database.Repositories;

/// <summary>Write-side access to the Collection table.</summary>
public sealed class CollectionRepository
{
    public Collection Insert(IWithinTransactionExecutor tx, int year, string name, DateTime nowUtc)
    {
        var parameters = new Dictionary<string, object?>
        {
            ["@Year"] = year,
            ["@Name"] = name,
            ["@NormalizedName"] = SearchKey.From(name),
        };
        DbTime.Add(parameters, "@CreatedAtUtc", nowUtc);
        return tx.ExecuteQuery(
            """
            INSERT INTO Collection (Year, Name, NormalizedName, CreatedAtUtcTicks, CreatedAtUtcIso)
            VALUES (@Year, @Name, @NormalizedName, @CreatedAtUtcTicks, @CreatedAtUtcIso)
            RETURNING *
            """,
            Map,
            parameters)[0];
    }

    public Collection? GetById(IWithinTransactionExecutor tx, int id)
    {
        return tx.ExecuteQuery("SELECT * FROM Collection WHERE Id = @Id", Map, new Dictionary<string, object?> { ["@Id"] = id })
            .FirstOrDefault();
    }

    public Collection? GetByYearAndNormalizedName(IWithinTransactionExecutor tx, int year, string normalizedName)
    {
        return tx.ExecuteQuery(
            "SELECT * FROM Collection WHERE Year = @Year AND NormalizedName = @NormalizedName",
            Map,
            new Dictionary<string, object?> { ["@Year"] = year, ["@NormalizedName"] = normalizedName }).FirstOrDefault();
    }

    public List<Collection> GetAll(IWithinTransactionExecutor tx)
    {
        return tx.ExecuteQuery("SELECT * FROM Collection ORDER BY Year, NormalizedName", Map);
    }

    public void Rename(IWithinTransactionExecutor tx, int id, string newName)
    {
        tx.ExecuteNonQuery(
            "UPDATE Collection SET Name = @Name, NormalizedName = @NormalizedName WHERE Id = @Id",
            new Dictionary<string, object?> { ["@Id"] = id, ["@Name"] = newName, ["@NormalizedName"] = SearchKey.From(newName) });
    }

    public void Delete(IWithinTransactionExecutor tx, int id)
    {
        tx.ExecuteNonQuery("DELETE FROM Collection WHERE Id = @Id", new Dictionary<string, object?> { ["@Id"] = id });
    }

    public static Collection Map(IRowParser row)
    {
        return new Collection(
            row.GetInt("Id"),
            row.GetInt("Year"),
            row.GetString("Name"),
            row.GetString("NormalizedName"),
            DbTime.Read(row, "CreatedAtUtc"));
    }
}
