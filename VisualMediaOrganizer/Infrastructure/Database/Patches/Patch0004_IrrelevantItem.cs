namespace VisualMediaOrganizer.Infrastructure.Database.Patches;

public sealed class Patch0004_IrrelevantItem : SqlPatch
{
    public Patch0004_IrrelevantItem()
        : base(4, "Remembered irrelevant items")
    {
    }

    protected override IEnumerable<string> Statements =>
    [
        $"""
        CREATE TABLE IrrelevantItem (
            Id INTEGER PRIMARY KEY AUTOINCREMENT,
            Sha256 TEXT NOT NULL,
            FileSize INTEGER NOT NULL,
            {Timestamp("FileCreatedAtUtc")},
            {Timestamp("FileModifiedAtUtc")},
            {Timestamp("FileTimestampUtc")},
            Year INTEGER NOT NULL,
            MediaType TEXT NOT NULL,
            FileName TEXT NOT NULL,
            Extension TEXT NOT NULL,
            MimeType TEXT NOT NULL,
            Orientation INTEGER NULL,
            StoredPath TEXT NULL,
            StoredPathKey TEXT NULL,
            ImportJobId INTEGER NULL REFERENCES ImportJob (Id),
            {Timestamp("MarkedIrrelevantAtUtc")}
        )
        """,
        "CREATE UNIQUE INDEX UX_IrrelevantItem_Sha256 ON IrrelevantItem (Sha256)",
        "CREATE UNIQUE INDEX UX_IrrelevantItem_StoredPathKey ON IrrelevantItem (StoredPathKey) WHERE StoredPathKey IS NOT NULL",
        "CREATE INDEX IX_IrrelevantItem_Year ON IrrelevantItem (Year)",
    ];
}
