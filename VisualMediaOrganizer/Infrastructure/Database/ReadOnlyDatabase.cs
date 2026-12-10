using Apollo.Core.Interfaces;

namespace VisualMediaOrganizer.Infrastructure.Database;

/// <summary>Runs read-only queries in a deferred transaction on a fresh accessor (one per call, never shared).</summary>
public sealed class ReadOnlyDatabase
{
    private readonly IDatabaseAccessorFactory _accessorFactory;

    public ReadOnlyDatabase(IDatabaseAccessorFactory accessorFactory)
    {
        _accessorFactory = accessorFactory;
    }

    public T Read<T>(Func<IWithinTransactionExecutor, T> query)
    {
        using var accessor = _accessorFactory.Create();
        return accessor.ExecuteInReadTransaction(query);
    }
}
