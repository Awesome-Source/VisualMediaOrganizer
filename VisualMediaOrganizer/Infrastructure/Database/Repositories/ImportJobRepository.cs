using System.Text.Json;
using Apollo.Core.Interfaces;
using VisualMediaOrganizer.Domain.Jobs;

namespace VisualMediaOrganizer.Infrastructure.Database.Repositories;

/// <summary>Write-side access to the job history.</summary>
public sealed class ImportJobRepository
{
    public int Insert(IWithinTransactionExecutor tx, JobKind kind, string? rootPath, DateTime nowUtc)
    {
        var parameters = new Dictionary<string, object?>
        {
            ["@Kind"] = DbEnum.Text(kind),
            ["@Status"] = DbEnum.Text(JobStatus.Running),
            ["@RootPath"] = rootPath,
        };
        DbTime.Add(parameters, "@StartedUtc", nowUtc);
        return tx.ExecuteQuery(
            """
            INSERT INTO ImportJob (Kind, StartedUtcTicks, StartedUtcIso, Status, RootPath)
            VALUES (@Kind, @StartedUtcTicks, @StartedUtcIso, @Status, @RootPath)
            RETURNING Id
            """,
            r => r.GetInt("Id"),
            parameters)[0];
    }

    public ImportJob? GetById(IWithinTransactionExecutor tx, int id)
    {
        return tx.ExecuteQuery("SELECT * FROM ImportJob WHERE Id = @Id", Map, new Dictionary<string, object?> { ["@Id"] = id })
            .FirstOrDefault();
    }

    /// <summary>The job history, newest first (page is 1-based).</summary>
    public List<ImportJob> List(IWithinTransactionExecutor tx, int page, int pageSize)
    {
        return tx.ExecuteQuery(
            "SELECT * FROM ImportJob ORDER BY Id DESC LIMIT @Take OFFSET @Skip",
            Map,
            new Dictionary<string, object?> { ["@Take"] = pageSize, ["@Skip"] = (page - 1) * pageSize });
    }

    public int Count(IWithinTransactionExecutor tx)
    {
        return tx.ExecuteQuery("SELECT COUNT(*) AS C FROM ImportJob", r => r.GetInt("C"))[0];
    }

    /// <summary>The most recent job of a kind.</summary>
    public ImportJob? GetLatest(IWithinTransactionExecutor tx, JobKind kind)
    {
        return tx.ExecuteQuery(
            "SELECT * FROM ImportJob WHERE Kind = @Kind ORDER BY Id DESC LIMIT 1",
            Map,
            new Dictionary<string, object?> { ["@Kind"] = DbEnum.Text(kind) }).FirstOrDefault();
    }

    public void Finish(
        IWithinTransactionExecutor tx,
        int id,
        JobStatus status,
        JobCounters counters,
        IReadOnlyCollection<JobErrorEntry> errors,
        DateTime nowUtc,
        string? reportJson = null)
    {
        var parameters = CounterParameters(counters);
        parameters["@Id"] = id;
        parameters["@Status"] = DbEnum.Text(status);
        parameters["@ErrorLogJson"] = errors.Count == 0 ? null : JsonSerializer.Serialize(errors);
        parameters["@ReportJson"] = reportJson;
        DbTime.Add(parameters, "@FinishedUtc", nowUtc);
        tx.ExecuteNonQuery(
            """
            UPDATE ImportJob SET Status = @Status, FinishedUtcTicks = @FinishedUtcTicks, FinishedUtcIso = @FinishedUtcIso,
                ScannedCount = @Scanned, NewCount = @New, KnownIrrelevantCount = @KnownIrrelevant, AlreadyInLibraryCount = @AlreadyInLibrary,
                DuplicateCount = @Duplicates, ImportedCount = @Imported, MarkedIrrelevantCount = @MarkedIrrelevant,
                WarningCount = @Warnings, ErrorCount = @Errors, CheckedCount = @Checked, MissingCount = @Missing,
                CorruptCount = @Corrupt, OrphanCount = @Orphan, ErrorLogJson = @ErrorLogJson, ReportJson = @ReportJson
            WHERE Id = @Id
            """,
            parameters);
    }

    /// <summary>Marks jobs still recorded as running (the app stopped while they ran) as interrupted.</summary>
    public int MarkRunningAsInterrupted(IWithinTransactionExecutor tx, DateTime nowUtc)
    {
        var parameters = new Dictionary<string, object?>
        {
            ["@Interrupted"] = DbEnum.Text(JobStatus.Interrupted),
            ["@Running"] = DbEnum.Text(JobStatus.Running),
        };
        DbTime.Add(parameters, "@FinishedUtc", nowUtc);
        return tx.ExecuteNonQuery(
            """
            UPDATE ImportJob SET Status = @Interrupted, FinishedUtcTicks = @FinishedUtcTicks, FinishedUtcIso = @FinishedUtcIso
            WHERE Status = @Running
            """,
            parameters);
    }

    private static Dictionary<string, object?> CounterParameters(JobCounters c)
    {
        return new Dictionary<string, object?>
        {
            ["@Scanned"] = c.Scanned,
            ["@New"] = c.New,
            ["@KnownIrrelevant"] = c.KnownIrrelevant,
            ["@AlreadyInLibrary"] = c.AlreadyInLibrary,
            ["@Duplicates"] = c.Duplicates,
            ["@Imported"] = c.Imported,
            ["@MarkedIrrelevant"] = c.MarkedIrrelevant,
            ["@Warnings"] = c.Warnings,
            ["@Errors"] = c.Errors,
            ["@Checked"] = c.Checked,
            ["@Missing"] = c.Missing,
            ["@Corrupt"] = c.Corrupt,
            ["@Orphan"] = c.Orphan,
        };
    }

    public static ImportJob Map(IRowParser row)
    {
        var counters = new JobCounters
        {
            Scanned = row.GetInt("ScannedCount"),
            New = row.GetInt("NewCount"),
            KnownIrrelevant = row.GetInt("KnownIrrelevantCount"),
            AlreadyInLibrary = row.GetInt("AlreadyInLibraryCount"),
            Duplicates = row.GetInt("DuplicateCount"),
            Imported = row.GetInt("ImportedCount"),
            MarkedIrrelevant = row.GetInt("MarkedIrrelevantCount"),
            Warnings = row.GetInt("WarningCount"),
            Errors = row.GetInt("ErrorCount"),
            Checked = row.GetInt("CheckedCount"),
            Missing = row.GetInt("MissingCount"),
            Corrupt = row.GetInt("CorruptCount"),
            Orphan = row.GetInt("OrphanCount"),
        };

        return new ImportJob(
            row.GetInt("Id"),
            DbEnum.Parse<JobKind>(row.GetString("Kind")),
            DbTime.Read(row, "StartedUtc"),
            DbTime.ReadNullable(row, "FinishedUtc"),
            DbEnum.Parse<JobStatus>(row.GetString("Status")),
            row.GetNullableString("RootPath"),
            counters,
            row.GetNullableString("ErrorLogJson"),
            row.GetNullableString("ReportJson"));
    }
}
