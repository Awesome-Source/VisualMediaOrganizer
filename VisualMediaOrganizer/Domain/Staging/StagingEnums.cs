namespace VisualMediaOrganizer.Domain.Staging;

public enum PendingImportStatus
{
    Scanning,
    Ready,
    Importing
}

public enum StagedItemKind
{
    New,
    KnownIrrelevant,
    AlreadyInLibrary
}

public enum StagingDecision
{
    Undecided,
    Collection,
    Irrelevant
}

public enum StagedWarningKind
{
    Inaccessible,
    Unreadable,
    NameTooLong,
    YearConflict,
    DuplicateConflict,
    InvalidCollectionName,
    BrowserUnsupported
}
