using Apollo.Core.DataObjects;
using Apollo.Core.Interfaces;

namespace VisualMediaOrganizer.Infrastructure.Database;

/// <summary>Stores installed patches in the PatchInfo table, which it creates if missing.</summary>
public sealed class PatchInfoRepository : IPatchInfoRepository
{
    private const string CreateTable =
        """
        CREATE TABLE IF NOT EXISTS PatchInfo (
            PatchNumber INTEGER NOT NULL PRIMARY KEY,
            Comment TEXT NOT NULL,
            InstalledAtTicks INTEGER NOT NULL,
            InstalledAtIso TEXT NOT NULL
        )
        """;

    private readonly TimeProvider _timeProvider;

    public PatchInfoRepository(TimeProvider timeProvider)
    {
        _timeProvider = timeProvider;
    }

    public List<PatchInstallationInfo> GetOrderedPatchInstallationInfos(IWithinTransactionExecutor withinTransactionExecutor)
    {
        withinTransactionExecutor.ExecuteNonQuery(CreateTable);
        return withinTransactionExecutor.ExecuteQuery(
            "SELECT PatchNumber, Comment, InstalledAtTicks FROM PatchInfo ORDER BY PatchNumber",
            r => new PatchInstallationInfo(
                r.GetInt("PatchNumber"),
                r.GetString("Comment"),
                new DateTime(r.GetLong("InstalledAtTicks"), DateTimeKind.Utc)));
    }

    public void RegisterPatchInstallation(IWithinTransactionExecutor withinTransactionExecutor, PatchMetaInfo patchInfo)
    {
        withinTransactionExecutor.ExecuteNonQuery(CreateTable);
        var parameters = new Dictionary<string, object?>
        {
            ["@PatchNumber"] = patchInfo.PatchNumber,
            ["@Comment"] = patchInfo.Comment,
        };
        DbTime.Add(parameters, "@InstalledAt", _timeProvider.GetUtcNow().UtcDateTime);
        withinTransactionExecutor.ExecuteNonQuery(
            "INSERT INTO PatchInfo (PatchNumber, Comment, InstalledAtTicks, InstalledAtIso) VALUES (@PatchNumber, @Comment, @InstalledAtTicks, @InstalledAtIso)",
            parameters);
    }
}
