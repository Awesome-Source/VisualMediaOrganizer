namespace VisualMediaOrganizer.Infrastructure.Database.Patches;

public sealed class Patch0001_Collection : SqlPatch
{
    public Patch0001_Collection()
        : base(1, "Collections")
    {
    }

    protected override IEnumerable<string> Statements =>
    [
        $"""
        CREATE TABLE Collection (
            Id INTEGER PRIMARY KEY AUTOINCREMENT,
            Year INTEGER NOT NULL,
            Name TEXT NOT NULL,
            NormalizedName TEXT NOT NULL,
            {Timestamp("CreatedAtUtc")}
        )
        """,
        "CREATE UNIQUE INDEX UX_Collection_Year_NormalizedName ON Collection (Year, NormalizedName)",
    ];
}
