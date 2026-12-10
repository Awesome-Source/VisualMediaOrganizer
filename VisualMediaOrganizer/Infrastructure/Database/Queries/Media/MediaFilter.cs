using VisualMediaOrganizer.Domain.Media;

namespace VisualMediaOrganizer.Infrastructure.Database.Queries.Media;

/// <summary>Filters of the library grid. Null means "any".</summary>
public sealed record MediaFilter
{
    public int? Year { get; init; }
    public int? CollectionId { get; init; }
    public bool? Labeled { get; init; }
    public bool? Located { get; init; }
    public bool? PeopleTagged { get; init; }
    public bool? FullyProcessed { get; init; }
    public MediaType? MediaType { get; init; }
    public int? LabelId { get; init; }
    public int? LocationId { get; init; }
    public int? PersonId { get; init; }
    public int? ImportJobId { get; init; }

    /// <summary>File name search: the normalized query is contained in FileNameKey.</summary>
    public string? Query { get; init; }
}
