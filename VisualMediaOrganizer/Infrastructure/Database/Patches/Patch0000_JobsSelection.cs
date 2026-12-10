namespace VisualMediaOrganizer.Infrastructure.Database.Patches;

public sealed class Patch0000_JobsSelection : SqlPatch
{
    public Patch0000_JobsSelection()
        : base(0, "Import jobs and selections")
    {
    }

    protected override IEnumerable<string> Statements =>
    [
        $"""
        CREATE TABLE ImportJob (
            Id INTEGER PRIMARY KEY AUTOINCREMENT,
            Kind TEXT NOT NULL,
            {Timestamp("StartedUtc")},
            {Timestamp("FinishedUtc", nullable: true)},
            Status TEXT NOT NULL,
            RootPath TEXT NULL,
            ScannedCount INTEGER NOT NULL DEFAULT 0,
            NewCount INTEGER NOT NULL DEFAULT 0,
            KnownIrrelevantCount INTEGER NOT NULL DEFAULT 0,
            AlreadyInLibraryCount INTEGER NOT NULL DEFAULT 0,
            DuplicateCount INTEGER NOT NULL DEFAULT 0,
            ImportedCount INTEGER NOT NULL DEFAULT 0,
            MarkedIrrelevantCount INTEGER NOT NULL DEFAULT 0,
            WarningCount INTEGER NOT NULL DEFAULT 0,
            ErrorCount INTEGER NOT NULL DEFAULT 0,
            CheckedCount INTEGER NOT NULL DEFAULT 0,
            MissingCount INTEGER NOT NULL DEFAULT 0,
            CorruptCount INTEGER NOT NULL DEFAULT 0,
            OrphanCount INTEGER NOT NULL DEFAULT 0,
            ErrorLogJson TEXT NULL,
            ReportJson TEXT NULL
        )
        """,
        "CREATE INDEX IX_ImportJob_Status ON ImportJob (Status)",
        "CREATE INDEX IX_ImportJob_StartedUtcTicks ON ImportJob (StartedUtcTicks)",
        $"""
        CREATE TABLE Selection (
            Id INTEGER PRIMARY KEY AUTOINCREMENT,
            {Timestamp("CreatedUtc")}
        )
        """,
        """
        CREATE TABLE SelectionItem (
            SelectionId INTEGER NOT NULL REFERENCES Selection (Id) ON DELETE CASCADE,
            ItemId INTEGER NOT NULL,
            PRIMARY KEY (SelectionId, ItemId)
        ) WITHOUT ROWID
        """,
    ];
}
