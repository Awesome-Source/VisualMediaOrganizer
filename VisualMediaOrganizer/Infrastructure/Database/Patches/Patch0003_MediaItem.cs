namespace VisualMediaOrganizer.Infrastructure.Database.Patches;

public sealed class Patch0003_MediaItem : SqlPatch
{
    public Patch0003_MediaItem()
        : base(3, "Library media items and their label/person/location joins")
    {
    }

    protected override IEnumerable<string> Statements =>
    [
        $"""
        CREATE TABLE MediaItem (
            Id INTEGER PRIMARY KEY AUTOINCREMENT,
            Sha256 TEXT NOT NULL,
            FileSize INTEGER NOT NULL,
            {Timestamp("FileCreatedAtUtc")},
            {Timestamp("FileModifiedAtUtc")},
            {Timestamp("FileTimestampUtc")},
            Year INTEGER NOT NULL,
            MediaType TEXT NOT NULL,
            FileName TEXT NOT NULL,
            FileNameKey TEXT NOT NULL,
            Extension TEXT NOT NULL,
            MimeType TEXT NOT NULL,
            Orientation INTEGER NULL,
            CollectionId INTEGER NOT NULL REFERENCES Collection (Id) ON DELETE RESTRICT,
            LabelCount INTEGER NOT NULL DEFAULT 0,
            LocationCount INTEGER NOT NULL DEFAULT 0,
            PersonCount INTEGER NOT NULL DEFAULT 0,
            NoLabel INTEGER NOT NULL DEFAULT 0,
            NoLocation INTEGER NOT NULL DEFAULT 0,
            NoPerson INTEGER NOT NULL DEFAULT 0,
            IsLabeled INTEGER GENERATED ALWAYS AS (LabelCount > 0 OR NoLabel) VIRTUAL,
            IsLocated INTEGER GENERATED ALWAYS AS (LocationCount > 0 OR NoLocation) VIRTUAL,
            IsPeopleTagged INTEGER GENERATED ALWAYS AS (PersonCount > 0 OR NoPerson) VIRTUAL,
            IsFullyProcessed INTEGER GENERATED ALWAYS AS ((LabelCount > 0 OR NoLabel) AND (LocationCount > 0 OR NoLocation) AND (PersonCount > 0 OR NoPerson)) VIRTUAL,
            StoredPath TEXT NOT NULL,
            StoredPathKey TEXT NOT NULL,
            ImportJobId INTEGER NULL REFERENCES ImportJob (Id),
            {Timestamp("ImportedAtUtc")},
            {Timestamp("UpdatedAtUtc")}
        )
        """,
        "CREATE UNIQUE INDEX UX_MediaItem_Sha256 ON MediaItem (Sha256)",
        "CREATE UNIQUE INDEX UX_MediaItem_StoredPathKey ON MediaItem (StoredPathKey)",
        "CREATE INDEX IX_MediaItem_Year ON MediaItem (Year)",
        "CREATE INDEX IX_MediaItem_CollectionId ON MediaItem (CollectionId)",
        "CREATE INDEX IX_MediaItem_ImportJobId ON MediaItem (ImportJobId)",
        "CREATE INDEX IX_MediaItem_IsLabeled ON MediaItem (IsLabeled)",
        "CREATE INDEX IX_MediaItem_IsLocated ON MediaItem (IsLocated)",
        "CREATE INDEX IX_MediaItem_IsPeopleTagged ON MediaItem (IsPeopleTagged)",
        "CREATE INDEX IX_MediaItem_IsFullyProcessed ON MediaItem (IsFullyProcessed)",
        "CREATE INDEX IX_MediaItem_Timestamp_Id ON MediaItem (FileTimestampUtcTicks, Id)",
        "CREATE INDEX IX_MediaItem_FileNameKey_Id ON MediaItem (FileNameKey, Id)",
        "CREATE INDEX IX_MediaItem_FileSize_Id ON MediaItem (FileSize, Id)",
        .. JoinTable("MediaLabel", "Label"),
        .. JoinTable("MediaPerson", "Person"),
        .. JoinTable("MediaLocation", "Location"),
    ];

    private static IEnumerable<string> JoinTable(string table, string tagTable) =>
    [
        $"""
        CREATE TABLE {table} (
            MediaItemId INTEGER NOT NULL REFERENCES MediaItem (Id) ON DELETE CASCADE,
            TagId INTEGER NOT NULL REFERENCES {tagTable} (Id) ON DELETE CASCADE,
            PRIMARY KEY (MediaItemId, TagId)
        ) WITHOUT ROWID
        """,
        $"CREATE INDEX IX_{table}_TagId ON {table} (TagId)",
    ];
}
