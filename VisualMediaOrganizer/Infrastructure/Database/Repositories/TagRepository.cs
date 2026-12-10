using Apollo.Core.Interfaces;
using VisualMediaOrganizer.Domain.Common;
using VisualMediaOrganizer.Domain.Tags;

namespace VisualMediaOrganizer.Infrastructure.Database.Repositories;

/// <summary>Write-side access to the Label, Person and Location tables.</summary>
public sealed class TagRepository
{
    public Tag? GetById(IWithinTransactionExecutor tx, TagKind kind, int id)
    {
        return tx.ExecuteQuery(
            $"SELECT * FROM {TagTables.TagTable(kind)} WHERE Id = @Id",
            r => Map(r, kind),
            new Dictionary<string, object?> { ["@Id"] = id }).FirstOrDefault();
    }

    /// <summary>Finds a tag by its exact (case-sensitive) name.</summary>
    public Tag? GetByName(IWithinTransactionExecutor tx, TagKind kind, string name)
    {
        return tx.ExecuteQuery(
            $"SELECT * FROM {TagTables.TagTable(kind)} WHERE Name = @Name",
            r => Map(r, kind),
            new Dictionary<string, object?> { ["@Name"] = name }).FirstOrDefault();
    }

    public Tag Insert(IWithinTransactionExecutor tx, TagKind kind, string name)
    {
        return tx.ExecuteQuery(
            $"INSERT INTO {TagTables.TagTable(kind)} (Name, NameKey, UsageCount) VALUES (@Name, @NameKey, 0) RETURNING *",
            r => Map(r, kind),
            new Dictionary<string, object?> { ["@Name"] = name, ["@NameKey"] = SearchKey.From(name) })[0];
    }

    public Tag GetOrCreate(IWithinTransactionExecutor tx, TagKind kind, string name)
    {
        return GetByName(tx, kind, name) ?? Insert(tx, kind, name);
    }

    public void Rename(IWithinTransactionExecutor tx, TagKind kind, int id, string newName)
    {
        tx.ExecuteNonQuery(
            $"UPDATE {TagTables.TagTable(kind)} SET Name = @Name, NameKey = @NameKey WHERE Id = @Id",
            new Dictionary<string, object?> { ["@Id"] = id, ["@Name"] = newName, ["@NameKey"] = SearchKey.From(newName) });
    }

    public void Delete(IWithinTransactionExecutor tx, TagKind kind, int id)
    {
        tx.ExecuteNonQuery(
            $"DELETE FROM {TagTables.TagTable(kind)} WHERE Id = @Id",
            new Dictionary<string, object?> { ["@Id"] = id });
    }

    /// <summary>Records that the tag was applied to at least one item.</summary>
    public void Touch(IWithinTransactionExecutor tx, TagKind kind, int id, DateTime nowUtc)
    {
        var parameters = new Dictionary<string, object?> { ["@Id"] = id };
        DbTime.Add(parameters, "@LastUsedUtc", nowUtc);
        tx.ExecuteNonQuery(
            $"UPDATE {TagTables.TagTable(kind)} SET LastUsedUtcTicks = @LastUsedUtcTicks, LastUsedUtcIso = @LastUsedUtcIso WHERE Id = @Id",
            parameters);
    }

    /// <summary>Recomputes the usage counts of the given tags from the items currently carrying them.</summary>
    public void RecountUsage(IWithinTransactionExecutor tx, TagKind kind, IEnumerable<int> tagIds)
    {
        var table = TagTables.TagTable(kind);
        var countQuery = $"SELECT COUNT(*) FROM {TagTables.JoinTable(kind)} WHERE TagId = {table}.Id";

        foreach (var tagId in tagIds.Distinct())
        {
            tx.ExecuteNonQuery(
                $"UPDATE {table} SET UsageCount = ({countQuery}) WHERE Id = @Id",
                new Dictionary<string, object?> { ["@Id"] = tagId });
        }
    }

    public static Tag Map(IRowParser row, TagKind kind)
    {
        return new Tag(
            row.GetInt("Id"),
            kind,
            row.GetString("Name"),
            row.GetString("NameKey"),
            DbTime.ReadNullable(row, "LastUsedUtc"),
            row.GetInt("UsageCount"));
    }
}
