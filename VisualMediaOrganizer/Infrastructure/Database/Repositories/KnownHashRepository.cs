using Apollo.Core.Interfaces;

namespace VisualMediaOrganizer.Infrastructure.Database.Repositories;

/// <summary>Looks up which hashes are already in the library or remembered as irrelevant, in batches of at most 500.</summary>
public sealed class KnownHashRepository
{
    public const int BatchSize = 500;

    public HashSet<string> FindInLibrary(IWithinTransactionExecutor tx, IReadOnlyCollection<string> hashes)
    {
        return Find(tx, "MediaItem", hashes);
    }

    public HashSet<string> FindIrrelevant(IWithinTransactionExecutor tx, IReadOnlyCollection<string> hashes)
    {
        return Find(tx, "IrrelevantItem", hashes);
    }

    private static HashSet<string> Find(IWithinTransactionExecutor tx, string table, IReadOnlyCollection<string> hashes)
    {
        var found = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var chunk in hashes.Distinct(StringComparer.OrdinalIgnoreCase).Chunk(BatchSize))
        {
            var parameters = new Dictionary<string, object?>();
            for (var i = 0; i < chunk.Length; i++)
            {
                parameters[$"@h{i}"] = chunk[i];
            }

            var placeholders = string.Join(", ", parameters.Keys);
            var rows = tx.ExecuteQuery($"SELECT Sha256 FROM {table} WHERE Sha256 IN ({placeholders})", r => r.GetString("Sha256"), parameters);
            found.UnionWith(rows);
        }

        return found;
    }
}
