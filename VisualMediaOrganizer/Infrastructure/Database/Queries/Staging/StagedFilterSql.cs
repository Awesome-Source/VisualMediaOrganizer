namespace VisualMediaOrganizer.Infrastructure.Database.Queries.Staging;

/// <summary>Translates a <see cref="StagedItemFilter"/> into a WHERE clause on StagedItem (alias s).</summary>
public static class StagedFilterSql
{
    public static SqlWhere Build(StagedItemFilter filter)
    {
        var where = new SqlWhere();

        if (filter.Kind.HasValue)
        {
            where.Add("s.Kind = @FKind", "@FKind", DbEnum.Text(filter.Kind.Value));
        }

        if (filter.NeedsDecision)
        {
            where.Add("s.Kind <> 'AlreadyInLibrary'");
        }

        if (filter.Decision.HasValue)
        {
            where.Add("s.Decision = @FDecision", "@FDecision", DbEnum.Text(filter.Decision.Value));
        }

        if (filter.Year.HasValue)
        {
            where.Add("s.Year = @FYear", "@FYear", filter.Year.Value);
        }

        if (filter.Collection != null)
        {
            AddCollection(where, filter.Collection);
        }

        if (filter.HasWarning.HasValue)
        {
            var exists = "EXISTS (SELECT 1 FROM StagedWarning w WHERE w.StagedItemId = s.Id)";
            where.Add(filter.HasWarning.Value ? exists : $"NOT {exists}");
        }

        if (!string.IsNullOrWhiteSpace(filter.Query))
        {
            where.Add($"s.FileNameKey LIKE @FQuery {LikePattern.EscapeClause}", "@FQuery", LikePattern.Contains(filter.Query));
        }

        return where;
    }

    private static void AddCollection(SqlWhere where, StagedCollectionNode node)
    {
        switch (node.Kind)
        {
            case StagedCollectionNodeKind.Assigned:
                where.Add("s.Decision = 'Collection' AND s.CollectionId = @FCollectionId", "@FCollectionId", node.CollectionId);
                break;
            case StagedCollectionNodeKind.Detected:
                where.Add("s.DetectedCollectionName = @FDetectedName", "@FDetectedName", node.Name);
                break;
        }
    }
}
