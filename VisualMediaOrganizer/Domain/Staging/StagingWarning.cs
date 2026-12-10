namespace VisualMediaOrganizer.Domain.Staging;

/// <summary>A warning produced by the scan, before it is persisted as a StagedWarning row.</summary>
public sealed record StagingWarning(string FullPath, StagedWarningKind Kind, string Message)
{
    public static StagingWarning Inaccessible(string path, string reason) =>
        new(path, StagedWarningKind.Inaccessible, $"Folder could not be accessed and was skipped: {reason}");

    public static StagingWarning Unreadable(string path, string reason) =>
        new(path, StagedWarningKind.Unreadable, $"File could not be read and was not staged: {reason}");

    public static StagingWarning NameTooLong(string path) =>
        new(path, StagedWarningKind.NameTooLong, "File name too long: the file was not staged.");

    public static StagingWarning YearConflict(string path, int folderYear, int timestampYear) =>
        new(path, StagedWarningKind.YearConflict, $"The folder year {folderYear} differs from the file timestamp year {timestampYear}; the folder year is used.");

    public static StagingWarning DuplicateConflict(string path, IEnumerable<string> collections) =>
        new(path, StagedWarningKind.DuplicateConflict, $"The same file was found in different collections ({string.Join(", ", collections)}); no collection was prefilled.");

    public static StagingWarning InvalidCollectionName(string path, string folderName, string reason) =>
        new(path, StagedWarningKind.InvalidCollectionName, $"The folder name '{folderName}' is not a valid collection name ({reason}); no collection was prefilled.");

    public static StagingWarning BrowserUnsupported(string path) =>
        new(path, StagedWarningKind.BrowserUnsupported, "The browser cannot display this format; the viewer shows a large thumbnail or a placeholder instead.");
}
