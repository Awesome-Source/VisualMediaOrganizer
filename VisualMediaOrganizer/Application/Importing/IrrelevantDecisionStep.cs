using VisualMediaOrganizer.Domain.Staging;
using VisualMediaOrganizer.Infrastructure.Database;
using VisualMediaOrganizer.Infrastructure.Database.Repositories;

namespace VisualMediaOrganizer.Application.Importing;

/// <summary>
/// Step 5.5.2, in one transaction: items decided irrelevant are remembered as IrrelevantItem (without a file; an existing
/// row of a known-irrelevant item is kept) and leave staging. No file is copied.
/// </summary>
public sealed class IrrelevantDecisionStep
{
    private readonly IDatabaseAccessorFactory _accessorFactory;
    private readonly StagedItemRepository _stagedItems;
    private readonly IrrelevantItemRepository _irrelevantItems;
    private readonly TimeProvider _timeProvider;

    public IrrelevantDecisionStep(
        IDatabaseAccessorFactory accessorFactory,
        StagedItemRepository stagedItems,
        IrrelevantItemRepository irrelevantItems,
        TimeProvider timeProvider)
    {
        _accessorFactory = accessorFactory;
        _stagedItems = stagedItems;
        _irrelevantItems = irrelevantItems;
        _timeProvider = timeProvider;
    }

    /// <summary>Returns the number of items marked irrelevant.</summary>
    public int Run(int importJobId)
    {
        using var accessor = _accessorFactory.Create();
        return accessor.ExecuteInTransaction(tx =>
        {
            var now = _timeProvider.GetUtcNow().UtcDateTime;
            var items = _stagedItems.GetByDecision(tx, StagingDecision.Irrelevant);
            foreach (var item in items)
            {
                _irrelevantItems.InsertIfMissing(tx, item.File, importJobId, now);
                _stagedItems.Delete(tx, item.Id);
            }

            return items.Count;
        });
    }
}
