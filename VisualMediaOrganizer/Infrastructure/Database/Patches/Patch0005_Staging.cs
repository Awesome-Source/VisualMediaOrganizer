namespace VisualMediaOrganizer.Infrastructure.Database.Patches;

public sealed class Patch0005_Staging : SqlPatch
{
    public Patch0005_Staging()
        : base(5, "Pending import (staging)")
    {
    }

    protected override IEnumerable<string> Statements =>
    [
        // CHECK (Id = 1) enforces that at most one pending import exists.
        $"""
        CREATE TABLE PendingImport (
            Id INTEGER PRIMARY KEY CHECK (Id = 1),
            {Timestamp("CreatedUtc")},
            Status TEXT NOT NULL,
            RootPath TEXT NOT NULL,
            IsPrestructured INTEGER NOT NULL,
            ScanJobId INTEGER NOT NULL REFERENCES ImportJob (Id),
            ImportJobId INTEGER NULL REFERENCES ImportJob (Id)
        )
        """,
        $"""
        CREATE TABLE StagedItem (
            Id INTEGER PRIMARY KEY AUTOINCREMENT,
            PendingImportId INTEGER NOT NULL REFERENCES PendingImport (Id) ON DELETE CASCADE,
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
            Orientation INTEGER NULL,
            Kind TEXT NOT NULL,
            Decision TEXT NOT NULL,
            CollectionId INTEGER NULL REFERENCES Collection (Id) ON DELETE RESTRICT,
            DetectedYear INTEGER NULL,
            DetectedCollectionName TEXT NULL,
            HasYearConflict INTEGER NOT NULL DEFAULT 0,
            IsBrowserUnsupported INTEGER NOT NULL DEFAULT 0,
            ImportError TEXT NULL,
            CopyTempPath TEXT NULL
        )
        """,
        "CREATE UNIQUE INDEX UX_StagedItem_PendingImportId_Sha256 ON StagedItem (PendingImportId, Sha256)",
        "CREATE INDEX IX_StagedItem_PendingImportId ON StagedItem (PendingImportId)",
        "CREATE INDEX IX_StagedItem_Sha256 ON StagedItem (Sha256)",
        "CREATE INDEX IX_StagedItem_Decision ON StagedItem (Decision)",
        "CREATE INDEX IX_StagedItem_Kind ON StagedItem (Kind)",
        "CREATE INDEX IX_StagedItem_Year ON StagedItem (Year)",
        "CREATE INDEX IX_StagedItem_CollectionId ON StagedItem (CollectionId)",
        "CREATE INDEX IX_StagedItem_FileNameKey_Id ON StagedItem (FileNameKey, Id)",
        "CREATE INDEX IX_StagedItem_Timestamp_Id ON StagedItem (FileTimestampUtcTicks, Id)",
        "CREATE INDEX IX_StagedItem_FileSize_Id ON StagedItem (FileSize, Id)",
        """
        CREATE TABLE StagedSourceFile (
            Id INTEGER PRIMARY KEY AUTOINCREMENT,
            StagedItemId INTEGER NOT NULL REFERENCES StagedItem (Id) ON DELETE CASCADE,
            FullPath TEXT NOT NULL
        )
        """,
        "CREATE INDEX IX_StagedSourceFile_StagedItemId ON StagedSourceFile (StagedItemId)",
        """
        CREATE TABLE StagedWarning (
            Id INTEGER PRIMARY KEY AUTOINCREMENT,
            PendingImportId INTEGER NOT NULL REFERENCES PendingImport (Id) ON DELETE CASCADE,
            StagedItemId INTEGER NULL REFERENCES StagedItem (Id) ON DELETE CASCADE,
            FullPath TEXT NOT NULL,
            Kind TEXT NOT NULL,
            Message TEXT NOT NULL
        )
        """,
        "CREATE INDEX IX_StagedWarning_StagedItemId ON StagedWarning (StagedItemId)",
        "CREATE INDEX IX_StagedWarning_PendingImportId ON StagedWarning (PendingImportId)",
    ];
}
