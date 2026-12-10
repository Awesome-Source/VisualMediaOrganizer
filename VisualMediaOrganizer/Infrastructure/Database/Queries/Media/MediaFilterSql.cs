using VisualMediaOrganizer.Domain.Tags;

namespace VisualMediaOrganizer.Infrastructure.Database.Queries.Media;

/// <summary>Translates a <see cref="MediaFilter"/> into a WHERE clause on MediaItem (alias m), using the indexed flag columns.</summary>
public static class MediaFilterSql
{
    public static SqlWhere Build(MediaFilter filter)
    {
        var where = new SqlWhere();

        if (filter.Year.HasValue)
        {
            where.Add("m.Year = @FYear", "@FYear", filter.Year.Value);
        }

        if (filter.CollectionId.HasValue)
        {
            where.Add("m.CollectionId = @FCollectionId", "@FCollectionId", filter.CollectionId.Value);
        }

        AddFlag(where, "IsLabeled", filter.Labeled);
        AddFlag(where, "IsLocated", filter.Located);
        AddFlag(where, "IsPeopleTagged", filter.PeopleTagged);
        AddFlag(where, "IsFullyProcessed", filter.FullyProcessed);

        if (filter.MediaType.HasValue)
        {
            where.Add("m.MediaType = @FMediaType", "@FMediaType", DbEnum.Text(filter.MediaType.Value));
        }

        if (filter.ImportJobId.HasValue)
        {
            where.Add("m.ImportJobId = @FImportJobId", "@FImportJobId", filter.ImportJobId.Value);
        }

        AddTag(where, TagKind.Label, filter.LabelId);
        AddTag(where, TagKind.Location, filter.LocationId);
        AddTag(where, TagKind.Person, filter.PersonId);

        if (!string.IsNullOrWhiteSpace(filter.Query))
        {
            where.Add($"m.FileNameKey LIKE @FQuery {LikePattern.EscapeClause}", "@FQuery", LikePattern.Contains(filter.Query));
        }

        return where;
    }

    private static void AddFlag(SqlWhere where, string column, bool? value)
    {
        if (value.HasValue)
        {
            where.Add($"m.{column} = @F{column}", $"@F{column}", value.Value ? 1 : 0);
        }
    }

    /// <summary>Items carrying the tag.</summary>
    private static void AddTag(SqlWhere where, TagKind kind, int? tagId)
    {
        if (tagId.HasValue)
        {
            var join = TagTables.JoinTable(kind);
            var parameter = $"@F{join}TagId";
            where.Add($"EXISTS (SELECT 1 FROM {join} j WHERE j.MediaItemId = m.Id AND j.TagId = {parameter})", parameter, tagId.Value);
        }
    }
}
