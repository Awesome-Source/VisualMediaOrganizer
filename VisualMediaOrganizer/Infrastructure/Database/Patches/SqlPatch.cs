using Apollo.Core.DataObjects;
using Apollo.Core.Interfaces;

namespace VisualMediaOrganizer.Infrastructure.Database.Patches;

/// <summary>Base class for patches that consist of plain SQL statements.</summary>
public abstract class SqlPatch : IDatabasePatch
{
    protected SqlPatch(int patchNumber, string comment)
    {
        PatchMetaInfo = new PatchMetaInfo(patchNumber, comment);
    }

    public PatchMetaInfo PatchMetaInfo { get; }

    protected abstract IEnumerable<string> Statements { get; }

    public virtual void Execute(IWithinTransactionExecutor withinTransactionExecutor)
    {
        foreach (var statement in Statements)
        {
            withinTransactionExecutor.ExecuteNonQuery(statement);
        }
    }

    /// <summary>The two columns of a DateTime field: XTicks and XIso.</summary>
    protected static string Timestamp(string name, bool nullable = false)
    {
        var nullability = nullable ? "NULL" : "NOT NULL";
        return $"{name}Ticks INTEGER {nullability}, {name}Iso TEXT {nullability}";
    }
}
