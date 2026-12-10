using Apollo.Core.Interfaces;
using VisualMediaOrganizer.Domain.Jobs;
using VisualMediaOrganizer.Domain.Staging;
using VisualMediaOrganizer.Infrastructure.Database.Repositories;

namespace VisualMediaOrganizer.Infrastructure.Database.Queries;

/// <summary>Processing progress of one year.</summary>
public sealed record YearStats(
    int Year,
    int Total,
    int FullyProcessed,
    int MissingLabels,
    int MissingLocation,
    int MissingPeople,
    int Irrelevant);

/// <summary>Global numbers for the dashboard.</summary>
public sealed record GlobalStats(
    int LibraryItems,
    int FullyProcessed,
    int IrrelevantItems,
    int Collections,
    ImportJob? LastImport,
    PendingImportStatus? PendingImportStatus,
    int PendingImportItems);

/// <summary>Aggregates for the dashboard and the library sidebar.</summary>
public sealed class StatsQueryRepository
{
    public List<YearStats> Years(IWithinTransactionExecutor tx)
    {
        var library = tx.ExecuteQuery(
            """
            SELECT Year, COUNT(*) AS Total, SUM(IsFullyProcessed) AS FullyProcessed,
                SUM(1 - IsLabeled) AS MissingLabels, SUM(1 - IsLocated) AS MissingLocation, SUM(1 - IsPeopleTagged) AS MissingPeople
            FROM MediaItem GROUP BY Year
            """,
            r => new YearStats(r.GetInt("Year"), r.GetInt("Total"), r.GetInt("FullyProcessed"), r.GetInt("MissingLabels"),
                r.GetInt("MissingLocation"), r.GetInt("MissingPeople"), 0))
            .ToDictionary(y => y.Year);
        var irrelevant = tx.ExecuteQuery(
            "SELECT Year, COUNT(*) AS C FROM IrrelevantItem GROUP BY Year",
            r => (Year: r.GetInt("Year"), Count: r.GetInt("C")));

        foreach (var (year, count) in irrelevant)
        {
            library[year] = library.TryGetValue(year, out var stats)
                ? stats with { Irrelevant = count }
                : new YearStats(year, 0, 0, 0, 0, 0, count);
        }

        return library.Values.OrderByDescending(y => y.Year).ToList();
    }

    public GlobalStats Global(IWithinTransactionExecutor tx)
    {
        var counts = tx.ExecuteQuery(
            """
            SELECT
                (SELECT COUNT(*) FROM MediaItem) AS LibraryItems,
                (SELECT COUNT(*) FROM MediaItem WHERE IsFullyProcessed = 1) AS FullyProcessed,
                (SELECT COUNT(*) FROM IrrelevantItem) AS IrrelevantItems,
                (SELECT COUNT(*) FROM Collection) AS Collections,
                (SELECT COUNT(*) FROM StagedItem) AS PendingImportItems,
                (SELECT Status FROM PendingImport) AS PendingImportStatus
            """,
            r => (Library: r.GetInt("LibraryItems"), Fully: r.GetInt("FullyProcessed"), Irrelevant: r.GetInt("IrrelevantItems"),
                Collections: r.GetInt("Collections"), Pending: r.GetInt("PendingImportItems"), PendingStatus: r.GetNullableString("PendingImportStatus")))[0];
        var lastImport = tx.ExecuteQuery(
            "SELECT * FROM ImportJob WHERE Kind = 'Import' ORDER BY Id DESC LIMIT 1",
            ImportJobRepository.Map).FirstOrDefault();

        return new GlobalStats(
            counts.Library,
            counts.Fully,
            counts.Irrelevant,
            counts.Collections,
            lastImport,
            counts.PendingStatus == null ? null : DbEnum.Parse<PendingImportStatus>(counts.PendingStatus),
            counts.Pending);
    }
}
