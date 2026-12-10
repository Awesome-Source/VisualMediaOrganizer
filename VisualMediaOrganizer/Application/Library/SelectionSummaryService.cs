using VisualMediaOrganizer.Infrastructure.Database;
using VisualMediaOrganizer.Infrastructure.Database.Queries.Media;

namespace VisualMediaOrganizer.Application.Library;

/// <summary>
/// Summarizes a selection of library items for the action panel (years, collections, tags on all/some items).
/// The ids go through the Selection table like every bulk action.
/// </summary>
public sealed class SelectionSummaryService
{
    private readonly IDatabaseAccessorFactory _accessorFactory;
    private readonly MediaQueryRepository _mediaQueries;
    private readonly TimeProvider _timeProvider;

    public SelectionSummaryService(IDatabaseAccessorFactory accessorFactory, MediaQueryRepository mediaQueries, TimeProvider timeProvider)
    {
        _accessorFactory = accessorFactory;
        _mediaQueries = mediaQueries;
        _timeProvider = timeProvider;
    }

    public SelectionSummary Summarize(IReadOnlyCollection<int> ids)
    {
        if (ids.Count == 0)
        {
            return new SelectionSummary(0, [], [], [], [], [], 0, 0, 0);
        }

        using var accessor = _accessorFactory.Create();
        return accessor.ExecuteInTransaction(tx =>
        {
            var selectionId = SelectionWriter.Create(tx, ids, _timeProvider.GetUtcNow().UtcDateTime);
            var summary = _mediaQueries.SelectionSummary(tx, selectionId);
            SelectionWriter.Delete(tx, selectionId);
            return summary;
        });
    }
}
